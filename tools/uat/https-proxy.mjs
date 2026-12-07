// ORG-LOC-1.4 (D-159 g): UAT chạy https trong mạng LAN để điện thoại lấy được vị trí (trình duyệt chỉ cho định vị trên https / localhost).
// Chỉ dùng thư viện có sẵn của Node (https, http, net, fs) – không thêm gói.
//   https://<IP LAN | tên máy>:4443  → chuyển tiếp tới ng serve http://localhost:4200 (gồm /api → 5125 qua proxy của ng serve, websocket tải lại trang)
//   http://<IP LAN>:4480/            → trang hướng dẫn + tải chứng chỉ gốc /uat-ca.crt (cài lên điện thoại một lần để tin https của máy UAT)
// Chạy bởi tools/uat/start-uat.ps1 (chứng chỉ tạo bằng openssl của Git for Windows, nằm ngoài repo: %LOCALAPPDATA%\delicare-uat\certs).
//   node tools/uat/https-proxy.mjs --dir <thư mục chứng chỉ> [--port 4443] [--http-port 4480] [--target 4200]
import https from 'node:https';
import http from 'node:http';
import net from 'node:net';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

const argv = process.argv.slice(2);
const arg = (k, d) => { const i = argv.indexOf(k); return i >= 0 && argv[i + 1] ? argv[i + 1] : d; };
const dir = arg('--dir', path.join(process.env.LOCALAPPDATA || os.homedir(), 'delicare-uat', 'certs'));
const PORT = +arg('--port', 4443), HTTP_PORT = +arg('--http-port', 4480), TARGET = +arg('--target', 4200);
const read = f => fs.readFileSync(path.join(dir, f));
const ca = read('uat-ca.crt');
const ips = Object.values(os.networkInterfaces()).flat().filter(a => a && a.family === 'IPv4' && !a.internal).map(a => a.address);
const log = (...a) => console.log(new Date().toISOString(), ...a);

// Chuyển tiếp: đổi Host về localhost để ng serve (kiểm tên máy) nhận; giữ đường dẫn / thân lệnh nguyên vẹn.
const forward = (req, res) => {
  const headers = { ...req.headers, host: `localhost:${TARGET}`, 'x-forwarded-proto': 'https', 'x-forwarded-host': req.headers.host || '' };
  const up = http.request({ host: 'localhost', port: TARGET, method: req.method, path: req.url, headers }, r => { res.writeHead(r.statusCode || 502, r.headers); r.pipe(res); });
  up.on('error', e => { if (!res.headersSent) res.writeHead(502, { 'content-type': 'text/plain; charset=utf-8' }); res.end('Chưa kết nối được giao diện (ng serve cổng ' + TARGET + '): ' + e.message); });
  req.pipe(up);
};
const server = https.createServer({ key: read('uat.key'), cert: read('uat.crt') }, forward);
// Websocket (tải lại trang khi sửa mã) – nối thẳng 2 đầu.
server.on('upgrade', (req, sock, head) => {
  const up = net.connect(TARGET, 'localhost', () => { // ng serve có thể chỉ nghe ::1
    const lines = [`${req.method} ${req.url} HTTP/1.1`, ...Object.entries({ ...req.headers, host: `localhost:${TARGET}` }).map(([k, v]) => `${k}: ${v}`), '', ''];
    up.write(lines.join('\r\n')); if (head && head.length) up.write(head); sock.pipe(up).pipe(sock);
  });
  up.on('error', () => sock.destroy()); sock.on('error', () => up.destroy());
});
server.on('tlsClientError', () => { /* điện thoại chưa cài chứng chỉ gốc sẽ ngắt bắt tay – bỏ qua */ });
server.listen(PORT, '0.0.0.0', () => log(`https://localhost:${PORT} ${ips.map(ip => `https://${ip}:${PORT}`).join(' ')} → http://localhost:${TARGET}`));

const page = () => `<!doctype html><html lang="vi"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>DeliCare UAT – https</title>
<body style="font-family:system-ui,sans-serif;max-width:640px;margin:24px auto;padding:0 16px;line-height:1.5">
<h2>DeliCare UAT – mở bằng https</h2>
<p>Điện thoại cần mở bằng <b>https</b> để lấy được vị trí (chấm công QR, đặt vị trí điểm chấm công).</p>
<ol><li><a href="/uat-ca.crt" style="font-size:18px">Tải chứng chỉ gốc DeliCare UAT</a> và cài một lần:
<ul><li><b>Android</b>: Cài đặt → Bảo mật → Mã hóa &amp; thông tin xác thực → Cài chứng chỉ → Chứng chỉ CA → chọn tệp vừa tải.</li>
<li><b>iPhone</b>: mở tệp bằng Safari → Cài đặt → Đã tải về hồ sơ → Cài đặt; rồi Cài đặt → Cài đặt chung → Giới thiệu → Cài đặt tin cậy chứng nhận → bật DeliCare UAT.</li></ul></li>
<li>Mở: ${ips.map(ip => `<a href="https://${ip}:${PORT}/">https://${ip}:${PORT}/</a>`).join(' · ') || `https://&lt;IP máy UAT&gt;:${PORT}/`}</li></ol>
<p style="color:#666">Chứng chỉ chỉ dùng cho máy UAT trong mạng nội bộ – không dùng cho trang thật.</p></body></html>`;
http.createServer((req, res) => {
  if (req.url === '/uat-ca.crt') { res.writeHead(200, { 'content-type': 'application/x-x509-ca-cert', 'content-disposition': 'attachment; filename="DeliCare-UAT-CA.crt"' }); res.end(ca); return; }
  res.writeHead(200, { 'content-type': 'text/html; charset=utf-8' }); res.end(page());
}).listen(HTTP_PORT, '0.0.0.0', () => log(`http://<IP>:${HTTP_PORT}/ – hướng dẫn + chứng chỉ gốc`));
