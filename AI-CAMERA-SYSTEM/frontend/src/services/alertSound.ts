let context: AudioContext | undefined;
export function unlockAlertSound() {
  try {
    context ??= new AudioContext();
    if (context.state === 'suspended') void context.resume().catch(() => {});
  } catch { /* Browser audio is optional. */ }
}
export function beepForAlert() {
  if (localStorage.getItem('alert-sound-muted') === 'true' || context?.state !== 'running') return;
  const oscillator = context.createOscillator();
  const volume = context.createGain();
  oscillator.type = 'sine'; oscillator.frequency.value = 880;
  volume.gain.setValueAtTime(.12, context.currentTime);
  volume.gain.exponentialRampToValueAtTime(.001, context.currentTime + .25);
  oscillator.connect(volume); volume.connect(context.destination);
  oscillator.start(); oscillator.stop(context.currentTime + .25);
  oscillator.onended = () => { oscillator.disconnect(); volume.disconnect(); };
}
