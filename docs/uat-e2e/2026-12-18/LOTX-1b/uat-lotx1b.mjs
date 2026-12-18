// LOTX-1b UAT giao diện thật (Chrome headless qua CDP) – uat.ops-wh: gạo 70 kg = 50 (lô B) + 20 (lô A) từ 2 lô; tem bao dở → Tải PDF.
// Mật khẩu đọc từ tệp (không in). Ảnh 1366 + 390.
import { spawn } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

const FE = 'http://localhost:4208', API = 'http://localhost:5198/api';
const OUT = process.argv[2];
const DL = process.argv[3];
const PASSFILE = process.argv[4];
const raw = fs.readFileSync(PASSFILE, 'utf8');
const PASS = (/UAT_PASSWORD\s*=\s*(.+)/.exec(raw) || [null, raw])[1].trim().replace(/^(['"])(.*)\1$/, '$2');
const USER = 'uat.ops-wh';
const WH = 'B37F04CA-7559-48A7-4739-08DF5CCCDF3E'.toLowerCase(), RICE = '0D33DDE0-56F0-4473-ADCD-08DF5CCCDF60'.toLowerCase();
const LOT_A = 'LO-261218-NC00321-05', LOT_B = 'LO-261218-NC00321-06';
fs.mkdirSync(OUT, { recursive: true }); fs.mkdirSync(DL, { recursive: true });

const CHROME = 'C:/Program Files/Google/Chrome/Application/chrome.exe';
const port = 9300 + Math.floor(Math.random() * 600);
const prof = fs.mkdtempSync(path.join(os.tmpdir(), 'dc-lotx-'));
const chrome = spawn(CHROME, ['--headless=new', `--remote-debugging-port=${port}`, `--user-data-dir=${prof}`, '--no-first-run', '--disable-gpu', '--hide-scrollbars', 'about:blank'], { stdio: 'ignore' });
const sleep = ms => new Promise(r => setTimeout(r, ms));
let ws, seq = 0; const pending = new Map(); const jsErr = [], apiErr = [];
async function connect() { for (let i = 0; i < 80; i++) { try { const t = await (await fetch(`http://127.0.0.1:${port}/json/list`)).json(); const p = t.find(x => x.type === 'page'); if (p) return p.webSocketDebuggerUrl; } catch { } await sleep(250); } throw new Error('no chrome'); }
const send = (method, params = {}) => new Promise(res => { const id = ++seq; pending.set(id, res); ws.send(JSON.stringify({ id, method, params })); });
const js = async (e, timeout = 20000) => { const r = await Promise.race([send('Runtime.evaluate', { expression: e, awaitPromise: true, returnByValue: true }), sleep(timeout).then(() => ({ timeout: true }))]); if (r.result?.exceptionDetails) console.log('  ! eval', r.result.exceptionDetails.exception?.description?.split('\n')[0]); return r.timeout ? undefined : r.result?.result?.value; };
let shot = 0;
async function size(w, h, mobile) { await send('Emulation.setDeviceMetricsOverride', { width: w, height: h, deviceScaleFactor: 1, mobile, screenWidth: w, screenHeight: h }); await sleep(700); }
async function snap(name) {
  shot++;
  for (const [w, h, m] of [[1366, 900, false], [390, 844, true]]) {
    await size(w, h, m);
    const r = await send('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(path.join(OUT, `${String(shot).padStart(2, '0')}-${name}-${w}.png`), Buffer.from(r.result.data, 'base64'));
  }
  await size(1366, 900, false);
}
const waitFor = async (expr, ms = 15000) => { const t = Date.now(); while (Date.now() - t < ms) { if (await js(expr)) return true; await sleep(300); } return false; };
const modalText = () => js(`(()=>{const m=[...document.querySelectorAll('.modal.overlay')].pop();return m?m.innerText.replace(/\\s+/g,' ').slice(0,900):''})()`);
const log = [];
const step = (k, msg) => { log.push({ k, msg }); console.log(k, '–', msg); };

try {
  ws = new WebSocket(await connect()); await new Promise(r => ws.onopen = r);
  ws.onmessage = e => { const x = JSON.parse(e.data); if (x.id && pending.has(x.id)) { pending.get(x.id)(x); pending.delete(x.id); } else if (x.method === 'Runtime.exceptionThrown') jsErr.push(x.params.exceptionDetails.exception?.description?.split('\n')[0]); else if (x.method === 'Network.responseReceived' && x.params.response.status >= 400 && /\/api\//.test(x.params.response.url)) apiErr.push(x.params.response.status + ' ' + x.params.response.url.replace(/^.*\/api\//, '')); };
  await send('Page.enable'); await send('Runtime.enable'); await send('Network.enable');
  await send('Browser.setDownloadBehavior', { behavior: 'allow', downloadPath: DL.replace(/\//g, '\\') });
  await size(1366, 900, false);
  await send('Page.navigate', { url: FE + '/?r=' + Date.now() }); await sleep(3000);
  const ok = await js(`(localStorage.clear(),sessionStorage.clear(),fetch('/api/Authentication/Login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({userName:${JSON.stringify(USER)},passWord:${JSON.stringify(PASS)}})}).then(r=>r.json()).then(x=>{if(!x.data||!x.data.token)return false;localStorage.setItem('authen',JSON.stringify({...x.data,expireTime:Date.now()+x.data.expireTime*1000}));return true}))`);
  if (!ok) throw new Error('login failed');
  await send('Page.navigate', { url: FE + '/?r=' + Date.now() + '#/quan-tri/scm-docs' });
  await waitFor(`!!(window.APP && APP.issueForm && APP.lotLabels && document.querySelector('#content') && document.querySelector('#content').innerText.length>50)`, 30000); await sleep(1500);

  // 0. In tem lô B: 2 kiện (25 kg / kiện) → Tải PDF (ghi cỡ kiện).
  const lots = await js(`Store.query('InventoryBalance/GetByLot',{WarehouseId:${JSON.stringify(WH)},IngredientId:${JSON.stringify(RICE)}}).then(x=>(x.list&&x.list.length&&x.list||(x.data&&(x.data.listData||x.data))||[]).map(r=>({id:r.materialLotId,no:r.lotNumber,exp:r.expiryDate,onHand:r.onHandQuantity})))`);
  const lotB = (lots || []).find(l => l.no === LOT_B), lotA = (lots || []).find(l => l.no === LOT_A);
  step('0', `lô: ${JSON.stringify(lots)}`);
  await js(`(APP.lotLabels([{id:${JSON.stringify(lotB.id)},lotNumber:${JSON.stringify(LOT_B)},ingredientName:'[DEMO] Gạo DEMOSQ88WLGAO',expiryDate:${JSON.stringify(lotB.exp)},copies:2}]),true)`);
  await waitFor(`!!document.querySelector('#ltDl')`); await snap('in-tem-lo-B-2-kien');
  const before = fs.readdirSync(DL).length;
  await js(`(document.querySelector('#ltDl').click(),true)`);
  await waitFor(`false`, 4000);
  step('0', `Tải PDF tem lô B: tệp mới ${fs.readdirSync(DL).length - before}`);
  await js(`(document.querySelectorAll('.modal.overlay').forEach(m=>m.remove()),true)`);

  // 1. Lập phiếu xuất Khác gạo 70 kg ở kho [DEMO] (giao diện: chọn kho, nguyên liệu, số lượng).
  await js(`(APP.issueForm({warehouseId:${JSON.stringify(WH)}}),true)`);
  await waitFor(`!!document.querySelector('#ifLines [data-f="ing"]')`);
  await js(`(()=>{const m=[...document.querySelectorAll('.modal.overlay')].pop();const wh=m.querySelector('#ifWh');const o=[...wh.options].find(o=>o.value.toLowerCase()===${JSON.stringify(WH)});wh.value=o.value;wh.dispatchEvent(new Event('change',{bubbles:true}));return true})()`);
  await sleep(800);
  await js(`(()=>{const m=[...document.querySelectorAll('.modal.overlay')].pop();const s=m.querySelector('[data-f="ing"]');const o=[...s.options].find(o=>o.value.toLowerCase()===${JSON.stringify(RICE)});s.value=o.value;s.dispatchEvent(new Event('change',{bubbles:true}));return true})()`);
  await sleep(800);
  await js(`(()=>{const m=[...document.querySelectorAll('.modal.overlay')].pop();const q=m.querySelector('[data-f="q"]');q.value='70';q.dispatchEvent(new Event('change',{bubbles:true}));m.querySelector('#ifReason').value='[DEMO] LOTX-1b – thử xuất gạo 70 kg từ 2 lô';return true})()`);
  await waitFor(`/Gợi ý/.test(([...document.querySelectorAll('.modal.overlay')].pop()||{}).innerText||'')`);
  await sleep(500);
  step('1', 'form: ' + (await modalText()).slice(0, 400));
  await snap('lap-phieu-gao-70-goi-y');
  await js(`(()=>{const m=[...document.querySelectorAll('.modal.overlay')].pop();m.querySelector('#ifReason').dispatchEvent(new Event('input',{bubbles:true}));m.querySelector('#ifDraft').click();return true})()`);
  await waitFor(`/Đã lưu phiếu xuất nháp/.test(document.body.innerText)`);
  const no = await js(`(document.body.innerText.match(/Đã lưu phiếu xuất nháp\\s+(PX-\\d{6}-\\d{4})/)||[])[1]`);
  step('1', 'phiếu nháp ' + no);
  const iss = await js(`Store.query('MaterialIssue/GetAll',{WarehouseId:${JSON.stringify(WH)},Page:1,PageSize:50}).then(x=>((x.list&&x.list.length&&x.list||(x.data&&x.data.listData)||[]).find(r=>(r.issueNumber||r.IssueNumber)===${JSON.stringify(no)})||{}))`);
  const id = iss.id || iss.Id;

  // 2. Quét lô: nhập 50 rồi quét lô B (lô mới hơn 15 ngày – hàng khô, không hỏi lý do) → tách dòng; quét lô A cho 20 còn lại.
  await sleep(800);
  await js(`(APP.issueScan(${JSON.stringify(id)}),true)`);
  await waitFor(`!!document.querySelector('#isQty')`);
  step('2', 'mở hộp quét: ' + (await modalText()).slice(0, 400));
  await snap('hop-quet-truoc');
  const scan = async (code, qty) => {
    await js(`(()=>{const m=[...document.querySelectorAll('.modal.overlay')].pop();const q=m.querySelector('#isQty');q.value=${JSON.stringify(qty ?? '')};const i=m.querySelector('[data-scan]');i.value=${JSON.stringify(code)};i.dispatchEvent(new KeyboardEvent('keydown',{key:'Enter',bubbles:true}));return true})()`);
    await waitFor(`(()=>{const m=[...document.querySelectorAll('.modal.overlay')].pop();const s=m&&m.querySelector('[data-scan-msg]');return !!(s&&s.innerText.trim())||!!(m&&m.querySelector('#isReason').innerText.trim())})()`);
    await sleep(600);
    return js(`(()=>{const m=[...document.querySelectorAll('.modal.overlay')].pop();return {msg:m.querySelector('[data-scan-msg]').innerText.trim(),reason:m.querySelector('#isReason').innerText.trim(),rows:[...m.querySelectorAll('#isRows tr')].map(t=>t.innerText.replace(/\\s+/g,' ').trim()),prog:m.querySelector('#isProg').innerText.trim()}})()`);
  };
  const s1 = await scan(LOT_B, '50');
  step('2', 'quét B (50): ' + JSON.stringify(s1));
  await snap('quet-lo-B-50-tach-dong');
  const s2 = await scan(LOT_A);
  step('2', 'quét A (còn lại): ' + JSON.stringify(s2));
  await snap('quet-lo-A-20-du');

  // 3. Ghi sổ → lô B còn 30 kg (không chia hết 25) → hộp In tem bao dở tự mở → Tải PDF.
  await js(`(()=>{const m=[...document.querySelectorAll('.modal.overlay')].pop();m.querySelector('#isPost').click();return true})()`);
  await waitFor(`!![...document.querySelectorAll('.modal.overlay')].pop()?.innerText.match(/Ghi sổ phiếu xuất/)`);
  await snap('xac-nhan-ghi-so');
  await js(`(()=>{const m=[...document.querySelectorAll('.modal.overlay')].pop();const b=[...m.querySelectorAll('button')].find(b=>/Ghi sổ xuất kho/.test(b.innerText));b.click();return true})()`);
  const opened = await waitFor(`!!document.querySelector('#opDl')`, 15000);
  step('3', 'hộp tem bao dở: ' + (opened ? await modalText() : 'KHÔNG MỞ'));
  if (opened) {
    await snap('tem-bao-do-hop');
    await js(`(document.querySelector('#opPv').click(),true)`); await sleep(1500);
    await snap('tem-bao-do-xem');
    await js(`(()=>{const ms=[...document.querySelectorAll('.modal.overlay')];if(ms.length>1)ms.pop().remove();return true})()`);
    const b2 = new Set(fs.readdirSync(DL));
    await js(`(document.querySelector('#opDl').click(),true)`);
    await waitFor(`/tem bao dở/.test(document.body.innerText)`, 8000); await sleep(2500);
    const nf = fs.readdirSync(DL).filter(f => !b2.has(f));
    const head = nf.length ? fs.readFileSync(path.join(DL, nf[0])).subarray(0, 4).toString() : '';
    step('3', `Tải PDF tem bao dở: ${nf.join(', ')} (đầu tệp ${head})`);
    await snap('tem-bao-do-da-tai');
  }
  const det = await js(`Store.query('MaterialIssue/GetDetail',{id:${JSON.stringify(id)}}).then(x=>({st:x.data.materialIssue.status,lines:(x.data.listLine||[]).map(l=>[l.lotNumber,l.quantity,l.lotConfirmed,l.openPackAfter])}))`);
  step('4', 'phiếu sau ghi sổ: ' + JSON.stringify(det));
  const bal = await js(`Store.query('InventoryBalance/GetByLot',{WarehouseId:${JSON.stringify(WH)},IngredientId:${JSON.stringify(RICE)}}).then(x=>JSON.stringify((x.list&&x.list.length&&x.list||(x.data&&(x.data.listData||x.data))||[]).map?.(r=>[r.lotNumber,r.onHandQuantity,r.openPack,r.packSize])||x.message))`);
  step('4', 'tồn lô: ' + bal);
} catch (e) { console.log('LỖI', e.message); step('ERR', e.message); }
finally {
  step('js', JSON.stringify(jsErr)); step('api', JSON.stringify(apiErr));
  fs.writeFileSync(path.join(OUT, 'uat-log.json'), JSON.stringify(log, null, 1));
  chrome.kill();
}
