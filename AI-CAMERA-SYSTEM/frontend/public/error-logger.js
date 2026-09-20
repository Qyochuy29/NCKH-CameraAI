window.onerror = function(msg, url, lineNo, columnNo, error) {
  var d = document.createElement('div');
  d.style.position = 'fixed'; d.style.top = '0'; d.style.left = '0';
  d.style.background = 'red'; d.style.color = 'white'; d.style.zIndex = '999999';
  d.style.padding = '20px';
  d.innerHTML = 'ERROR: ' + msg + '<br>Line: ' + lineNo + '<br>Stack: ' + (error ? error.stack : '');
  document.body.appendChild(d);
};
console.error = function(msg) {
  var d = document.createElement('div');
  d.style.position = 'fixed'; d.style.bottom = '0'; d.style.left = '0';
  d.style.background = 'orange'; d.style.color = 'black'; d.style.zIndex = '999999';
  d.style.padding = '20px';
  d.innerHTML = 'CONSOLE ERROR: ' + msg;
  document.body.appendChild(d);
};
