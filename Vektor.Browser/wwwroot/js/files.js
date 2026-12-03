// Direct browser-native text import and download for Vektor settings and parameters.
// Both operations originate from an explicit Avalonia button click.
const LIMIT_BYTES = 5 * 1024 * 1024;

export async function pickTextFile(accept) {
  return await new Promise((resolve, reject) => {
    const input = document.createElement('input');
    input.type = 'file';
    input.accept = accept;
    input.style.display = 'none';
    let settled = false;
    function finish(value, error) {
      if (settled) return;
      settled = true;
      input.remove();
      if (error) reject(error); else resolve(value);
    }
    input.addEventListener('change', async () => {
      const file = input.files?.[0];
      if (!file) return finish(null);
      if (file.size > LIMIT_BYTES) return finish(null, new Error('File exceeds 5 MB limit.'));
      try {
        const text = await file.text();
        finish(JSON.stringify({ name: file.name, text }));
      } catch (error) { finish(null, error); }
    }, { once: true });
    input.addEventListener('cancel', () => finish(null), { once: true });
    document.body.append(input);
    input.click();
  });
}

export function downloadText(filename, content, mime) {
  const safeName = String(filename).replace(/[\\/:*?"<>|]/g, '_').slice(0, 128) || 'vektor-export.txt';
  const blob = new Blob([content], {type: mime || 'text/plain;charset=utf-8'});
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = safeName;
  a.style.display = 'none';
  document.body.append(a);
  try { a.click(); } finally {
    a.remove();
    // Allow Chrome's download to start before revoking the object URL.
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }
}
