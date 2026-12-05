// Extreu les imatges JPEG (DCTDecode) d'un PDF: node pdfimg.js <pdf> <carpeta sortida> [mida mínima en bytes]
const fs = require('fs'), path = require('path');
const [, , pdf, out, minArg] = process.argv;
const min = parseInt(minArg || '60000', 10);
const b = fs.readFileSync(pdf);
fs.mkdirSync(out, { recursive: true });
let i = 0, n = 0;
while (true) {
  const s = b.indexOf('stream', i, 'latin1');
  if (s < 0) break;
  const dictStart = b.lastIndexOf('<<', s, 'latin1');
  const dict = b.slice(Math.max(0, dictStart), s).toString('latin1');
  let ds = s + 6; if (b[ds] === 0x0d) ds++; if (b[ds] === 0x0a) ds++;
  const e = b.indexOf('endstream', ds, 'latin1');
  if (e < 0) break;
  if (/DCTDecode/.test(dict) && e - ds >= min) {
    const w = (dict.match(/\/Width\s+(\d+)/) || [])[1], h = (dict.match(/\/Height\s+(\d+)/) || [])[1];
    const name = `img_${String(n).padStart(3, '0')}_${w}x${h}.jpg`;
    fs.writeFileSync(path.join(out, name), b.slice(ds, e));
    n++;
  }
  i = e + 9;
}
console.log(n + ' imatges');
