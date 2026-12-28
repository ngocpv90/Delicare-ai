// DLM-3, DLM-7: ảnh và thao tác thật trên hai màn (Món ăn, Chia suất) với dữ liệu [DEMO] DLM. UAT_PASSWORD=… node tools/dlm/ui-luong.mjs <thư mục ảnh>
import '../uat/local-env.mjs';
import { launch, sleep } from '../uat/browser.mjs';
import { token, client } from '../uat/lib.mjs';
const FE = process.env.UAT_FE || 'http://localhost:4290', OUT = process.argv[2] || 'docs/frontend-handoff/assets/dinh-luong-mon/thuc-te', PW = process.env.UAT_PASSWORD;
const adm = client(await token('admin', PW)), all = (await adm.get('/Dish/GetAll', { SearchText: 'DLM', Page: 1, PageSize: 50 })).listData, id = k => all.find(x => x.code === 'DLM-' + k).id;
const b = await launch({ fe: FE }); let bad = 0; const ok = (c, t) => { if (!c) bad++; console.log((c ? '  ✓ ' : '  ✗ ') + t); };
const pz = async () => (await b.js(`(document.querySelector('[data-pz]')||{}).innerText||''`)).replace(/\s*\n+\s*/g, ' | ');
const shots = async n => { for (const [w, h] of [[1366, 900], [820, 1180], [390, 844]]) { await b.size(w, h); await sleep(400); await b.shot(`${OUT}/${n}-${w}.png`, w < 1000); } for (const w of [320, 1024, 1920]) { await b.size(w, 900); ok(await b.js('document.documentElement.scrollWidth <= innerWidth + 1'), `${n}: không tràn ngang ${w}`); } await b.size(1366, 900); };
const open = async k => { await b.go('menu-dish-detail?id=' + id(k)); await b.waitFor(`!!document.querySelector('[data-pz] .pz-t')`, 15000); await sleep(700); };
const fine = async t => { const e = b.drain(), x = await b.techText(); ok(!e.js.length && !e.http.length && !x.length, `${t}: không lỗi JS / máy chủ, không chữ kỹ thuật ${JSON.stringify([e, x])}`); };
const put = (k, v) => b.js(`(()=>{const i=[...document.querySelectorAll('[data-k]')].find(x=>x.dataset.k.startsWith(${JSON.stringify(k)}));i.focus();i.value=${JSON.stringify(v)};i.dispatchEvent(new Event('input',{bubbles:true}))})()`);
try {
  await b.login('uat.ops-kit-head', PW);
  await open('THIT'); await put('size', '170'); await sleep(1100); let t = await pz(); console.log(t.slice(0, 700)); ok(/109 g/.test(await b.js(`document.querySelector('.pz-t').innerHTML`)) || /109/.test(await b.js(`[...document.querySelectorAll('[data-k^="cooked"]')].map(x=>x.value).join()`)), 'thịt 90 → 109 g khi 140 → 170 g');
  await shots('mon-thit-kho-doi'); await fine('Món ăn, đang đổi');
  await b.js(`document.querySelector('[data-p=cancel]').click()`); await sleep(1500); ok(!(await b.js(`!!document.querySelector('.pz-sv')`)), 'Hủy → về số đang áp dụng');
  await open('COM'); t = await pz(); ok(/lần nở/.test(t) && /109 g/.test(t), 'cơm: nở 2,3 → 109 g'); await b.shot(OUT + '/mon-com-1366.png');
  await open('NEM'); await b.js(`document.querySelector('[data-gs="1"]').click()`); await sleep(1200); ok(await b.js(`document.querySelector('#pzS').value`) === '3', 'món theo cái: bước 1'); await b.shot(OUT + '/mon-nem-1366.png');
  await b.js(`document.querySelector('[data-p=save]').click()`); await sleep(3000); t = await pz(); ok(/Nháp/.test(t) && /Bỏ bản nháp/.test(t), 'Lưu nháp → mở đúng bản nháp: ' + t.slice(0, 120));
  await b.js(`(()=>{const a=document.querySelector('#pzAdd');a.value='Hành lá (sơ chế)';a.dispatchEvent(new Event('input',{bubbles:true}));a.dispatchEvent(new Event('change',{bubbles:true}))})()`); await sleep(500);
  if (await b.js(`!document.querySelector('#pzAq').classList.contains('hide')`)) { await b.js(`document.querySelector('#pzAn').value='5';document.querySelector('#pzAb').click()`); await sleep(4000); t = await pz(); ok(/Hành lá/.test(t), 'thêm nguyên liệu 5 g'); ok((await b.js(`[...document.querySelectorAll('[data-k^="cooked"]')].map(x=>x.value).join()`)).endsWith('5'), 'lượng chín 5 g'); } else ok(false, 'thêm nguyên liệu: không nhận tên');
  await b.js(`(()=>{const x=[...document.querySelectorAll('[data-rm]')].pop();x.click()})()`); await sleep(700); await b.click('Bỏ'); await sleep(3000); ok(!/Hành lá/.test((await pz())), 'bỏ nguyên liệu');
  await b.js(`document.querySelector('.pz-his').open=true`); await sleep(600); await b.js(`document.querySelectorAll('.pz-his tr.rt-v').forEach((x,i)=>i<2&&x.click())`); await sleep(1500); await b.js(`document.querySelector('.pz-his').scrollIntoView()`); await b.shot(OUT + '/mon-lich-su-1366.png'); ok(!/100 suất/.test(await b.text()), 'không còn chữ "100 suất"');
  await fine('Món ăn, lưu nháp');
  await b.js(`document.querySelector('[data-p=apply]').click()`); await sleep(2500); await b.shot(OUT + '/mon-ap-dung-1366.png'); ok(await b.has('Sớm nhất'), 'hộp Áp dụng (ngày, lý do) dùng lại'); await b.closeModals();
  await b.js(`document.querySelector('[data-p=drop]').click()`); await sleep(700); await b.click('Bỏ bản nháp'); await sleep(3000); t = await pz(); ok(!/Nháp/.test(t) && /cái/.test(t), 'bỏ bản nháp → công thức đang áp dụng');
  await b.click('Định mức & giá'); await sleep(1500); t = await b.text(); ok(/Định mức 1 suất/.test(t) && !/100 suất/.test(t), 'tab Định mức & giá theo 1 suất'); await b.shot(OUT + '/mon-dinh-muc-1366.png'); await fine('Định mức & giá');
  await b.go('menu-dish'); await sleep(800); 
  await b.login('uat.ops-kit', PW); await b.go('log-packing-order?date=2029-06-05&tab=serve'); await b.waitFor(`/Phiếu chia/.test(document.body.innerText)`, 15000); await sleep(1200);
  t = (await b.text()).replace(/\s*\n+\s*/g, ' | '); console.log(t.slice(0, 900)); ok(/350 g/.test(t) && /70 kg/.test(t) && /Các điểm còn lại/.test(t), 'phiếu chia: 350 g, 70 kg, dòng chuẩn riêng');
  ok(await b.js(`document.querySelectorAll('.lp-sv tr.sp').length`) === 1, 'một dòng riêng tô nền'); await shots('chia-suat'); await fine('Phiếu chia');
  await b.js(`window.__h='';window.open=()=>({document:{write:h=>window.__h+=h,close(){}}});document.querySelector('[data-lpprint]').click()`); const html = await b.js('window.__h'); ok(/Tem dán thùng/.test(html) && /350 g \/ suất/.test(html), 'bản in có tem');
  const { writeFileSync } = await import('node:fs'); writeFileSync(OUT + '/in.tmp.html', html.replace(/<script>.*?<\/script>/, ''));
  await b.click('Cần chia'); await sleep(900); ok(await b.js(`!!document.querySelector('.lp-sz')`), 'ô ma trận ghi 350 g'); await b.shot(OUT + '/chia-suat-can-chia-1366.png');
  await b.size(794, 1123); await b.navigate('file:///' + (await import('node:path')).resolve(OUT, 'in.tmp.html').replace(/\\/g, '/')); await b.shot(OUT + '/chia-suat-ban-in-a4.png'); (await import('node:fs')).unlinkSync(OUT + '/in.tmp.html');
} catch (x) { bad++; console.log('LỖI', x.message); await b.size(1366, 900); await b.shot(OUT + '/loi.png'); } finally { b.chrome.kill(); }
console.log(bad ? `${bad} lỗi` : 'Đạt hết'); process.exit(bad ? 1 : 0);
