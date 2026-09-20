import assert from 'node:assert/strict';
const pages = await (await fetch('http://127.0.0.1:9226/json')).json();
const ws = new WebSocket(pages.find(p => p.type === 'page').webSocketDebuggerUrl);
await new Promise(resolve => ws.addEventListener('open', resolve, { once: true }));
let id = 0;
const pending = new Map();
const errors = [];
ws.addEventListener('message', ({ data }) => {
  const message = JSON.parse(data);
  if (message.id) {
    const entry = pending.get(message.id);
    pending.delete(message.id);
    message.error ? entry.reject(message.error) : entry.resolve(message.result);
  }
  if (message.method === 'Runtime.exceptionThrown') errors.push(message.params.exceptionDetails.text);
});
const call = (method, params = {}) => new Promise((resolve, reject) => {
  const requestId = ++id; pending.set(requestId, { resolve, reject });
  ws.send(JSON.stringify({ id: requestId, method, params }));
});
const evaluate = async expression => (await call('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true })).result.value;
const waitFor = async expression => {
  for (let i = 0; i < 100; i++) {
    if (await evaluate(expression)) return;
    await new Promise(resolve => setTimeout(resolve, 300));
  }
  throw new Error('Browser condition timed out: ' + expression);
};
await call('Runtime.enable');
await call('Page.enable');
try {
  for (const origin of ['http://localhost', 'http://localhost:3000']) {
    await call('Page.navigate', { url: origin + '/login' });
    await waitFor('!!document.querySelector("#username")');
    await evaluate(`document.querySelector('#username').value = 'admin'; document.querySelector('#password').value = 'deliberately-wrong-test-password'; document.querySelector('form').requestSubmit();`);
    await waitFor(`document.querySelector('[role="alert"]')?.textContent.includes('không đúng')`);
    assert.equal(await evaluate('location.pathname'), '/login');
    console.log(origin, 'wrong password: visible error, stays on login PASS');
    await evaluate(`document.querySelector('#password').value = 'admin'; document.querySelector('form').requestSubmit();`);
    await waitFor(`location.pathname === '/' && document.body.innerText.includes('System Overview') && document.body.innerText.includes('Total Cameras')`);
    console.log(origin, 'form login and dashboard PASS');
    await call('Page.navigate', { url: origin + '/live' });
    await waitFor(`document.body.innerText.includes('Test Webcam')`);
    console.log(origin, 'webcam entry PASS');
    await evaluate(`(async () => { const state = JSON.parse(localStorage.getItem('auth-storage')).state; await fetch('/api/auth/logout', { method:'POST', headers:{'Content-Type':'application/json',Authorization:'Bearer '+state.accessToken},body:JSON.stringify({refreshToken:state.refreshToken})});localStorage.removeItem('auth-storage'); })()`);
  }
  assert.deepEqual(errors, []);
  console.log('No uncaught browser exceptions PASS');
} finally {
  await call('Browser.close');
}
