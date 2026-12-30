// Sửa một tệp .xlsx (zip) không thư viện: giải nén mọi mục, cho hàm sửa XML, nén lại (DEFLATE). Chỉ dùng cho UAT.
import fs from 'node:fs';
import zlib from 'node:zlib';
function unzip(buf) {
  let eocd = buf.length - 22; while (eocd >= 0 && buf.readUInt32LE(eocd) !== 0x06054b50) eocd--;
  const count = buf.readUInt16LE(eocd + 10), cdOff = buf.readUInt32LE(eocd + 16); const files = []; let p = cdOff;
  for (let i = 0; i < count; i++) {
    const method = buf.readUInt16LE(p + 10), csize = buf.readUInt32LE(p + 20), nlen = buf.readUInt16LE(p + 28), elen = buf.readUInt16LE(p + 30), clen = buf.readUInt16LE(p + 32), lho = buf.readUInt32LE(p + 42);
    const name = buf.toString('utf8', p + 46, p + 46 + nlen), lnlen = buf.readUInt16LE(lho + 26), lelen = buf.readUInt16LE(lho + 28);
    const data = buf.subarray(lho + 30 + lnlen + lelen, lho + 30 + lnlen + lelen + csize);
    files.push([name, method === 8 ? zlib.inflateRawSync(data) : Buffer.from(data)]); p += 46 + nlen + elen + clen;
  }
  return files;
}
function zip(files) {
  const parts = [], cd = []; let off = 0;
  for (const [name, data] of files) {
    const nb = Buffer.from(name, 'utf8'), crc = zlib.crc32(data) >>> 0, cz = zlib.deflateRawSync(data);
    const lh = Buffer.alloc(30); lh.writeUInt32LE(0x04034b50, 0); lh.writeUInt16LE(20, 4); lh.writeUInt16LE(0x0800, 6); lh.writeUInt16LE(8, 8); lh.writeUInt32LE(crc, 14); lh.writeUInt32LE(cz.length, 18); lh.writeUInt32LE(data.length, 22); lh.writeUInt16LE(nb.length, 26);
    parts.push(lh, nb, cz);
    const ch = Buffer.alloc(46); ch.writeUInt32LE(0x02014b50, 0); ch.writeUInt16LE(20, 4); ch.writeUInt16LE(20, 6); ch.writeUInt16LE(0x0800, 8); ch.writeUInt16LE(8, 10); ch.writeUInt32LE(crc, 16); ch.writeUInt32LE(cz.length, 20); ch.writeUInt32LE(data.length, 24); ch.writeUInt16LE(nb.length, 28); ch.writeUInt32LE(off, 42);
    cd.push(ch, nb); off += 30 + nb.length + cz.length;
  }
  const cdb = Buffer.concat(cd), e = Buffer.alloc(22); e.writeUInt32LE(0x06054b50, 0); e.writeUInt16LE(files.length, 8); e.writeUInt16LE(files.length, 10); e.writeUInt32LE(cdb.length, 12); e.writeUInt32LE(off, 16);
  return Buffer.concat([...parts, cdb, e]);
}
/** Đặt giá trị số cho các ô (vd {'C10': 360}) ở trang tính đầu. */
export function setCells(inPath, outPath, cells) {
  const files = unzip(fs.readFileSync(inPath));
  const i = files.findIndex(([n]) => /xl\/worksheets\/sheet1\.xml$/.test(n));
  let xml = files[i][1].toString('utf8');
  for (const [ref, v] of Object.entries(cells)) {
    const re = new RegExp(`<((?:x:)?c) r="${ref}"([^>]*?)(/>|>[\\s\\S]*?</\\1>)`);
    const m = xml.match(re); if (!m) throw new Error('không thấy ô ' + ref);
    const attrs = m[2].replace(/\s+t="[^"]*"/, '');
    xml = xml.replace(re, `<${m[1]} r="${ref}"${attrs}><${m[1].replace(/c$/, 'v')}>${v}</${m[1].replace(/c$/, 'v')}></${m[1]}>`);
  }
  files[i][1] = Buffer.from(xml, 'utf8');
  fs.writeFileSync(outPath, zip(files));
}
export { unzip, zip };
