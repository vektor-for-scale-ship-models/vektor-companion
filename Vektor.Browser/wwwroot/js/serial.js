// Chrome desktop Web Serial adapter. No automatic device permission or reconnect.
// This module is imported once by the browser application before Avalonia starts.
let port = null;
let reader = null;
let writer = null;
let closing = null;
let opening = false;
const SETTINGS_KEY = 'vektor-browser-settings-v1';

export function available() {
  return Boolean(globalThis.isSecureContext && navigator.serial);
}

export function loadSettings() {
  try { return localStorage.getItem(SETTINGS_KEY); } catch { return null; }
}

export function saveSettings(json) {
  try { localStorage.setItem(SETTINGS_KEY, json); }
  catch (err) { console.warn('Could not persist Vektor browser settings', err); }
}

export async function openSelectedPort(baudRate) {
  if (!available()) throw new Error('Web Serial requires desktop Chrome on HTTPS or localhost.');
  if (port || closing || opening) throw new Error('USB serial is busy. Wait for the prior connection to close.');
  // Keep requestPort() at the start of this call: the browser requires the
  // user's Connect gesture. Do not silently reopen a previously granted port.
  opening = true;
  let selected = null;
  try {
    selected = await navigator.serial.requestPort();
    // Leave room for telemetry bursts while the single-threaded UI is busy.
    await selected.open({ baudRate, bufferSize: 65536 });
    const newReader = selected.readable.getReader();
    const newWriter = selected.writable.getWriter();
    port = selected;
    reader = newReader;
    writer = newWriter;
    return true;
  } catch (error) {
    if (selected) { try { await selected.close(); } catch { } }
    throw error;
  } finally {
    opening = false;
  }
}

function bytesToBase64(bytes) {
  // Limit interop allocations by reading the chunks provided by the stream reader.
  let ascii = '';
  for (let i = 0; i < bytes.length; i++) ascii += String.fromCharCode(bytes[i]);
  return btoa(ascii);
}

function base64ToBytes(text) {
  const binary = atob(text);
  const bytes = new Uint8Array(binary.length);
  for (let i = 0; i < binary.length; i++) bytes[i] = binary.charCodeAt(i);
  return bytes;
}

export async function readChunk() {
  const currentPort = port;
  // Chrome replaces the readable stream after recoverable serial errors. Keep
  // the same open port and writer; reopening would discard the vehicle session.
  for (let recovery = 0; ; recovery++) {
    const currentReader = reader;
    if (!currentPort || currentPort !== port || !currentReader) return null;
    try {
      const { value, done } = await currentReader.read();
      if (currentPort !== port || currentReader !== reader) return null;
      // Unexpected EOF is fatal; explicit Disconnect clears port before cancel().
      if (done) throw new Error('USB serial device disconnected.');
      return bytesToBase64(value || new Uint8Array());
    } catch (err) {
      if (currentPort !== port || currentReader !== reader) return null;
      const recoverable = ['BufferOverrunError', 'BreakError', 'FramingError', 'ParityError'].includes(err?.name);
      // Bound retries so a persistently failing device cannot monopolize the UI.
      if (!recoverable || !currentPort.readable || recovery >= 8) throw err;
      currentReader.releaseLock();
      reader = currentPort.readable.getReader();
      console.warn('USB serial read recovered:', err.name, err.message);
    }
  }
}

export async function writeChunk(encoded) {
  const currentWriter = writer;
  if (!port || !currentWriter) throw new Error('USB serial port is closed.');
  await currentWriter.write(base64ToBytes(encoded));
}

export async function closeSelectedPort() {
  if (closing) return closing;
  const oldPort = port, oldReader = reader, oldWriter = writer;
  port = null; reader = null; writer = null;
  if (!oldPort) return;
  closing = (async () => {
    try { await oldReader?.cancel(); } catch { }
    try { oldReader?.releaseLock(); } catch { }
    try { oldWriter?.releaseLock(); } catch { }
    try { await oldPort.close(); } catch (err) { console.warn('Serial close:', err); }
  })();
  try { await closing; } finally { closing = null; }
}

// If Chrome navigates away, stop transport regardless of Avalonia cleanup timing.
window.addEventListener('pagehide', () => { void closeSelectedPort(); });

// Chrome also emits a disconnect event when a USB device is unplugged. Release
// the old stream locks so reconnecting through the chooser works after replug.
// Check the specific port: another USB serial device may disconnect independently.
navigator.serial?.addEventListener?.('disconnect', (event) => {
  if (port && (event.port === port || event.target === port))
    void closeSelectedPort();
});
