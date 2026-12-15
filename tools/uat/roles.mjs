// UAT-ROLE-1 (D-146 a–e): 19 vai trò chuẩn MENU-5 → tài khoản uat.<mã>, nhân viên [UAT] NV-UAT-01…19 (tên giả), đơn vị theo ORG_STRUCTURE §1,
// chức vụ = mã chức vụ CÓ SẴN trên danh mục (không tạo chức vụ giả – vai trò không có chức vụ tương ứng để trống), ca (HC = hành chính, BEP = ca bếp),
// đơn vị mà tài khoản làm trưởng (chỉ gán khi đơn vị chưa có trưởng). SĐT giả 08990000NN – không trùng (PhoneMatcher khớp duy nhất).
export const ROLES = [
  { group: 'CEO', name: 'Nguyễn Văn An', unit: 'CEO', position: 'CV-GIAM-DOC', shift: 'HC', head: ['DLC'] },
  { group: 'CEO-PMO', name: 'Trần Thị Bình', unit: 'CEO-PMO', position: 'CV-TRO-LY-PHIEN-DICH', shift: 'HC' },
  { group: 'COO', name: 'Lê Văn Cường', unit: 'OPS', position: 'CV-GIAM-DOC-VAN-HANH-NHA-MAY', shift: 'HC', head: ['OPS'] },
  { group: 'OPS-PLAN', name: 'Phạm Thị Dung', unit: 'OPS-PLAN', position: null, shift: 'HC' },
  { group: 'OPS-SCM', name: 'Hoàng Văn Em', unit: 'OPS-SCM', position: 'CV-NHAN-VIEN-THU-MUA', shift: 'HC' },
  { group: 'OPS-WH', name: 'Vũ Thị Giang', unit: 'OPS-SCM', position: 'CV-QUAN-LY-KHO', shift: 'BEP' },
  { group: 'OPS-SCM-HEAD', name: 'Đặng Văn Hải', unit: 'OPS-SCM', position: 'CV-PHU-TRACH-THU-MUA', shift: 'HC', head: ['OPS-SCM'] },
  { group: 'OPS-KIT', name: 'Bùi Thị Hoa', unit: 'OPS-KIT', position: 'CV-QUAN-LY-BEP', shift: 'BEP' },
  { group: 'OPS-LOG', name: 'Đỗ Văn Khánh', unit: 'OPS-LOG', position: null, shift: 'BEP' },
  { group: 'OPS-POS', name: 'Ngô Thị Lan', unit: 'OPS-POS', position: null, shift: 'HC' },
  { group: 'OPS-MNT', name: 'Dương Văn Minh', unit: 'OPS-MNT', position: 'CV-NHAN-VIEN-KY-THUAT', shift: 'HC' },
  { group: 'SAL-SALES', name: 'Lý Thị Ngọc', unit: 'SAL-SALES', position: null, shift: 'HC' },
  { group: 'SAL-CON', name: 'Trịnh Văn Phúc', unit: 'SAL-CON', position: null, shift: 'HC' },
  { group: 'SAL-HEAD', name: 'Mai Thị Quỳnh', unit: 'SAL', position: null, shift: 'HC', head: ['SAL'] },
  { group: 'SAL-CS', name: 'Phan Văn Sơn', unit: 'SAL-CS', position: null, shift: 'HC' },
  { group: 'FIN-ACC', name: 'Cao Thị Thảo', unit: 'FIN-ACC', position: 'CV-KE-TOAN-TRUONG', shift: 'HC', head: ['FIN-ACC'] },
  { group: 'FIN-HR', name: 'Hồ Văn Tuấn', unit: 'FIN-HR', position: 'CV-TRUONG-PHONG-NHAN-SU', shift: 'HC', head: ['FIN-HR'] },
  { group: 'FIN-IT', name: 'Tạ Thị Uyên', unit: 'FIN-IT', position: 'CV-QUAN-LY-DU-LIEU-HE-THONG', shift: 'HC' },
  { group: 'QA', name: 'Lương Văn Việt', unit: 'QA-PROC', position: null, shift: 'BEP', head: ['QA'] },
  // KHO-2.1 (D-164 b): Nhân viên kho bảo quản (kho tại bếp) – số 21 cố định (20 là khách lẻ), không đổi số của 19 tài khoản trên.
  { group: 'OPS-KSTORE', name: 'Kiều Thị Xuân', unit: 'OPS-KIT', position: null, shift: 'BEP', no: '21' },
  // GH-2 (D-198 f): Tài xế – nhóm OPS-DRV chỉ có Chuyến của tôi (số 22 cố định).
  { group: 'OPS-DRV', name: 'Tô Văn Yên', unit: 'OPS-LOG', position: 'CV-LAI-XE', shift: 'BEP', no: '22' },
].map((r, i) => {
  const no = r.no || String(i + 1).padStart(2, '0');
  return { ...r, no, user: 'uat.' + r.group.toLowerCase(), code: 'NV-UAT-' + no, fullName: '[UAT] ' + r.name, phone: '08990000' + no, email: 'uat.' + r.group.toLowerCase() + '@delicare.test' };
});

/** Khách lẻ (D-146 f) – tài khoản RETAIL-2, không gắn nhân viên. */
export const RETAIL = { user: 'uat.khachle', name: '[UAT] Khách lẻ thử', phone: '0899000020', address: '[UAT] Số 1 phố Thử Nghiệm, P. Dịch Vọng, Q. Cầu Giấy, Hà Nội' };

/** ROLE-MULTI-1.5 (D-163 l): 4 tài khoản KIÊM NHIỆM (2 nhóm, có Vai trò chính) – chỉ tài khoản, không gắn nhân viên, không quản trị. */
export const MULTI = [
  { user: 'uat.kit-plan', groups: ['OPS-KIT', 'OPS-PLAN'], primary: 'OPS-KIT', note: 'Bếp kiêm Kế hoạch' },
  { user: 'uat.wh-scm', groups: ['OPS-WH', 'OPS-SCM'], primary: 'OPS-WH', note: 'Thủ kho kiêm Thu mua' },
  { user: 'uat.acc-hr', groups: ['FIN-ACC', 'FIN-HR'], primary: 'FIN-ACC', note: 'Kế toán kiêm Nhân sự' },
  { user: 'uat.ceo-coo', groups: ['CEO', 'COO'], primary: 'CEO', note: 'Giám đốc kiêm Giám đốc vận hành' },
];
