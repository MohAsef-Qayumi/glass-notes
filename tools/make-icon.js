// Draws the Glass Notes logo and writes assets/logo.png (256), assets/logo-128.png and
// assets/glassnotes.ico (16-256 px). No dependencies: `node tools/make-icon.js`
const fs = require('fs');
const path = require('path');
const zlib = require('zlib');

function draw(S) {
  const k = S / 64;
  const R = 15 * k;
  const px = Buffer.alloc(S * S * 4);
  const bars = [[20, 46], [30, 46], [40, 36]];
  for (let y = 0; y < S; y++) {
    for (let x = 0; x < S; x++) {
      const cx = x + 0.5, cy = y + 0.5;
      const qx = Math.max(Math.abs(cx - S / 2) - (S / 2 - 2 * k - R), 0);
      const qy = Math.max(Math.abs(cy - S / 2) - (S / 2 - 2 * k - R), 0);
      const a = Math.min(Math.max(0.5 - (Math.hypot(qx, qy) - R), 0), 1);
      const t = (x + y) / (2 * S);
      let r = 192 + (34 - 192) * t, g = 132 + (211 - 132) * t, b = 252 + (238 - 252) * t;
      for (const [by, bx] of bars) {
        const h = 4.5 * k, x0 = 18 * k + h / 2, x1 = bx * k - h / 2, my = by * k + h / 2;
        const dx = Math.max(x0 - cx, 0, cx - x1);
        const cov = Math.min(Math.max(h / 2 + 0.5 - Math.hypot(dx, cy - my), 0), 1);
        r += (255 - r) * cov; g += (255 - g) * cov; b += (255 - b) * cov;
      }
      const i = (y * S + x) * 4;
      px[i] = r; px[i + 1] = g; px[i + 2] = b; px[i + 3] = a * 255;
    }
  }
  return png(S, px);
}

const crcTable = Array.from({ length: 256 }, (_, n) => {
  let c = n;
  for (let j = 0; j < 8; j++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
  return c >>> 0;
});
const crc = (buf) => { let c = ~0; for (const b of buf) c = crcTable[(c ^ b) & 255] ^ (c >>> 8); return ~c >>> 0; };
function chunk(type, data) {
  const len = Buffer.alloc(4); len.writeUInt32BE(data.length);
  const td = Buffer.concat([Buffer.from(type), data]);
  const c = Buffer.alloc(4); c.writeUInt32BE(crc(td));
  return Buffer.concat([len, td, c]);
}
function png(S, px) {
  const ihdr = Buffer.alloc(13);
  ihdr.writeUInt32BE(S, 0); ihdr.writeUInt32BE(S, 4); ihdr[8] = 8; ihdr[9] = 6;
  const raw = Buffer.alloc((S * 4 + 1) * S);
  for (let y = 0; y < S; y++) px.copy(raw, y * (S * 4 + 1) + 1, y * S * 4, (y + 1) * S * 4);
  return Buffer.concat([
    Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]),
    chunk('IHDR', ihdr), chunk('IDAT', zlib.deflateSync(raw)), chunk('IEND', Buffer.alloc(0)),
  ]);
}

const out = path.join(__dirname, '..', 'assets');
fs.mkdirSync(out, { recursive: true });
fs.writeFileSync(path.join(out, 'logo.png'), draw(256));
fs.writeFileSync(path.join(out, 'logo-128.png'), draw(128));

// .ico with PNG-compressed entries
const sizes = [16, 20, 24, 32, 40, 48, 64, 256];
const images = sizes.map(draw);
const header = Buffer.alloc(6 + 16 * sizes.length);
header.writeUInt16LE(0, 0); header.writeUInt16LE(1, 2); header.writeUInt16LE(sizes.length, 4);
let offset = header.length;
sizes.forEach((s, i) => {
  const e = 6 + i * 16;
  header[e] = s >= 256 ? 0 : s; header[e + 1] = s >= 256 ? 0 : s;
  header.writeUInt16LE(1, e + 4); header.writeUInt16LE(32, e + 6);
  header.writeUInt32LE(images[i].length, e + 8); header.writeUInt32LE(offset, e + 12);
  offset += images[i].length;
});
fs.writeFileSync(path.join(out, 'glassnotes.ico'), Buffer.concat([header, ...images]));
console.log('wrote assets/logo.png, logo-128.png, glassnotes.ico');
