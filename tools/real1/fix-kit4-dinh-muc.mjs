// KIT4-E08-1 (UAT-FULL-4): sửa 3 công thức REAL-1 định mức sai đơn vị QUA LUỒNG PHIÊN BẢN (không sửa SQL, không đụng bản đã khóa):
// Bếp trưởng (uat.ops-kit-head) Tạo phiên bản mới chép bản đang áp dụng → sửa dòng sai → Gửi duyệt (ngày áp dụng sớm nhất hợp lệ) → COO (uat.coo) duyệt = khóa.
// Nguyên nhân: normalize.py coi số GAM / suất của dòng không ghi ĐVT kg là "đơn vị đếm × 100" (xem PROGRESS KIT4-E08-1).
// Số đúng (PROPOSED – BA/PO CONFIRM, Bếp trưởng xác nhận): Bún tươi 280 g / suất → 28 kg / 100 suất; Xôi 1 suất xôi / suất → 100 Suất / 100 suất;
// Tỏi gà 44 g tinh / suất, quy cách 1 Gói = 1 kg → 4,4 Gói / 100 suất, Gói là đơn vị đếm (số nguyên) → làm tròn lên 5 Gói / 100 suất.
// Chạy lại: bản đang áp dụng đã đúng → bỏ qua; đã có bản Chờ duyệt → chỉ duyệt. Dùng: REAL1_API=http://localhost:5198/api DC_USER=… DC_PASS=… UAT_PASS=… node tools/real1/fix-kit4-dinh-muc.mjs
import { login, ok, waitApi } from './lib.mjs';

const FIX = [
  { dish: 'MON-0564', ingredient: 'AD000007', name: 'Bún tươi', quantity: 28 },
  { dish: 'MON-0574', ingredient: 'AS0006', name: 'Xôi', quantity: 100 },
  { dish: 'MON-0374', ingredient: 'TGC0011', name: 'Tỏi gà CN 8-10', quantity: 5 },
];
const NOTE = 'KIT4-E08-1: sửa định mức nhầm đơn vị (gam ghi thành kg / đơn vị đếm) – PROPOSED – BA/PO CONFIRM';

await waitApi();
const kit = await login('uat.ops-kit-head'), coo = await login('uat.coo'), admin = await login('admin');
const find = async (url, code) => ((await kit.get(url + encodeURIComponent(code))).listData || []).find(x => x.code === code);
let fixed = 0, skipped = 0;
const bad = [];
for (const f of FIX) {
  const dish = await find('/Dish/GetAll?Page=1&PageSize=20&SearchText=', f.dish);
  if (!dish) { bad.push(`${f.dish}: không thấy món`); continue; }
  const versions = (await kit.get('/Recipe/GetByDishId?dishId=' + dish.id)).listData || [];
  const active = versions.find(v => v.recipe.isActive && v.recipe.status === 'Locked');
  // Bếp trưởng không có quyền xem danh mục nguyên liệu → lấy mã nguyên liệu theo tên dòng của chính công thức (tên trong món là duy nhất).
  const named = active ? ((await kit.get(`/RecipeLine/GetAll?Page=1&PageSize=100&RecipeId=${active.recipe.id}`)).listData || []).filter(l => l.ingredientName === f.name || l.ingredientName === f.name + ' (sơ chế)') : [];
  const ing = named.length === 1 ? { id: named[0].ingredientId } : null;
  if (!ing) { bad.push(`${f.dish}: không xác định được dòng ${f.name} (${f.ingredient})`); continue; }
  const activeLine = active?.listLine.find(l => l.ingredientId === ing.id && !l.isDeleted);
  if (activeLine && Number(activeLine.quantity) === f.quantity) { skipped++; console.log(`${f.dish}: ${active.recipe.versionCode} đã đúng (${f.quantity}) – bỏ qua`); continue; }
  let draft = versions.find(v => v.recipe.status === 'PendingApproval' || v.recipe.status === 'Draft');
  if (!draft) {
    const c = await kit.form('/Recipe/CreateVersion', { DishId: dish.id, CopyFromRecipeId: active?.recipe.id });
    if (!ok(c)) { bad.push(`${f.dish} tạo phiên bản: ${c.responseMessage}`); continue; }
    draft = (((await kit.get('/Recipe/GetByDishId?dishId=' + dish.id)).listData) || []).find(v => v.recipe.id === c.data.id);
  }
  const id = draft.recipe.id;
  if (draft.recipe.status === 'Draft') {
    const lines = (await kit.get(`/RecipeLine/GetAll?Page=1&PageSize=100&RecipeId=${id}`)).listData || [];
    const line = lines.find(l => l.ingredientId === ing.id);
    if (!line) { bad.push(`${f.dish}: bản ${draft.recipe.versionCode} không có dòng ${f.ingredient}`); continue; }
    if (Number(line.quantity) !== f.quantity) {
      const body = ingredientId => ({
        Id: line.id, RecipeId: id, IngredientId: ingredientId, Quantity: f.quantity, UnitId: line.unitId, ExpectedWasteRate: line.expectedWasteRate, PreparationNote: line.preparationNote,
        SortOrder: line.sortOrder, WastePercent: line.wastePercent, YieldPercent: line.yieldPercent, SequenceNo: line.sequenceNo, Note: line.note, SubstituteGroup: line.substituteGroup, MaxSharePct: line.maxSharePct,
      });
      let u = await kit.put('/RecipeLine/Update', body(line.ingredientId));
      // SCB-2.4: sơ chế đang bật – mã thô cần sơ chế phải đổi sang dạng "<tên> (sơ chế)" (cùng ĐVT); tra mã bằng tài khoản quản trị (Bếp trưởng không xem danh mục nguyên liệu).
      if (!ok(u) && /cần sơ chế/.test(u.responseMessage || '')) {
        const prepName = f.name + ' (sơ chế)';
        const prep = ((await admin.get('/Ingredient/GetAll?Page=1&PageSize=20&SearchText=' + encodeURIComponent(prepName))).listData || []).find(x => x.name === prepName);
        if (prep) u = await kit.put('/RecipeLine/Update', body(prep.id));
      }
      if (!ok(u)) { bad.push(`${f.dish} sửa dòng: ${u.responseMessage}`); continue; }
    }
    const check = await kit.get(`/Recipe/CheckApply?id=${id}`);
    const from = check.data?.earliestDate?.slice(0, 10);
    const s = await kit.form('/Recipe/Submit', { id, effectiveFrom: from });
    if (!ok(s)) { bad.push(`${f.dish} gửi duyệt: ${s.responseMessage}`); continue; }
  }
  const a = await coo.form('/Recipe/Approve', { Id: id, Note: NOTE });
  if (!ok(a)) { bad.push(`${f.dish} duyệt: ${a.responseMessage}`); continue; }
  const after = ((await kit.get('/Recipe/GetByDishId?dishId=' + dish.id)).listData || []).find(v => v.recipe.id === id)?.recipe;
  fixed++;
  console.log(`${f.dish}: ${after?.versionCode} ${after?.status} · áp dụng từ ${after?.effectiveFrom?.slice(0, 10)} · ${f.ingredient} = ${f.quantity} / 100 suất`);
}
console.log(`sửa ${fixed} · bỏ qua ${skipped} · lỗi ${bad.length}`);
bad.forEach(x => console.log('  ', x));
process.exit(bad.length ? 1 : 0);
