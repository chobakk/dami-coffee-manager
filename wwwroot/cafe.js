// Small browser helpers called from C# (printing, file download, clipboard, theme).
window.cafe = {
  print: () => setTimeout(() => window.print(), 150),
  download: (name, content, mime) => {
    const a = document.createElement('a');
    a.href = URL.createObjectURL(new Blob([content], { type: mime || 'text/plain' }));
    a.download = name; a.click();
    setTimeout(() => URL.revokeObjectURL(a.href), 1000);
  },
  copy: (text) => navigator.clipboard?.writeText(text),
  theme: (dark) => document.documentElement.classList.toggle('dark', !!dark),
  confirm: (msg) => window.confirm(msg),
  prompt: (msg) => window.prompt(msg),
  scrollTo: (id) => document.getElementById(id)?.scrollIntoView({ behavior: 'smooth', block: 'start' }),
  origin: () => location.origin,
  // print one element on its own (e.g. the QR table stand)
  printEl: (id) => {
    const el = document.getElementById(id); if (!el) return;
    const w = window.open('', '_blank', 'width=480,height=640');
    w.document.write(`<html dir="rtl"><head><link rel="stylesheet" href="${location.origin}/app.css"></head><body style="display:grid;place-items:center;min-height:100vh;margin:0">${el.outerHTML}</body></html>`);
    w.document.close(); w.onload = () => { w.focus(); w.print(); };
  },
};
