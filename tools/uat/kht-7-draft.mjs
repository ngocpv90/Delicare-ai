// KHT-7: tạo 1 tuần Nháp (Gợi ý cả tuần) trên DB dev cho lượt giao diện mở các hộp của tuần nháp (Hệ thống gợi ý, Nhập Excel, bấm ô).
// Dùng: UAT_API=http://localhost:5135 node tools/uat/kht-7-draft.mjs --yes [--week 2031-01-13]
import { APPLY, guard, token, client, ok, need } from './lib.mjs';
const arg = (k, d) => { const i = process.argv.indexOf('--' + k); return i > 0 ? process.argv[i + 1] : d; };
const WEEK = arg('week', '2031-01-13');
await guard();
if (!APPLY) { console.log('Chỉ thử – thêm --yes để chạy thật trên DB dev.'); process.exit(0); }
const KD = client(await token('uat.sal-sales', need('UAT_PASSWORD')));
const g = await KD.get('/Menu/GetWeek', { weekStart: WEEK });
if (g?.data?.menuId || g?.data?.id) { console.log('Đã có tuần ' + WEEK + ' – ' + (g.data.status || '')); process.exit(0); }
const r = await KD.form('/Menu/CreateWeek', { WeekStart: WEEK, Mode: 'SUGGEST' });
console.log(ok(r) ? 'Đã tạo nháp ' + WEEK : 'Lỗi: ' + (r?.responseMessage || r?.status));
