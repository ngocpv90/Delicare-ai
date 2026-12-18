// UAT-ROLE-1 (D-146 a–e) → ROLE-2 (D-202, 18/12/2026): 20 vai thực tế → tài khoản uat.<mã>, nhân viên [UAT] NV-UAT-NN (tên giả, số CỐ ĐỊNH – không đánh lại),
// đơn vị theo ORG_STRUCTURE §1 (10 bộ phận), chức vụ = mã chức vụ CÓ SẴN (không tạo chức vụ giả), ca (HC = hành chính, BEP = ca bếp),
// đơn vị mà tài khoản làm trưởng (head; takeHead = lấy lại quyền trưởng từ nhân viên [UAT] khác – vd trưởng cũ là uat.fin-acc). SĐT giả 08990000NN.
// Trưởng kiểu cộng thêm (D-202 m): group = nhóm trưởng, base = nhóm nhân viên → tài khoản thuộc 2 nhóm (Vai trò chính = nhóm trưởng).
// OPS-SUPPORT "Hỗ trợ vận hành" (khối SYSTEM – máy chủ chặn gán cho tài khoản nhân viên, quản trị cấp quyền tay) không có tài khoản uat.* – thử bằng admin.
// Nhóm ngừng (OPS-PLAN, OPS-SCM, OPS-KSTORE, OPS-POS, OPS-MNT, SAL-CON, SAL-CS) và kiêm nhiệm uat.kit-plan / uat.wh-scm bỏ (D-202 i, o) → setup-roles khóa (tài khoản lạ).
export const ROLES = [
  { group: 'CEO', name: 'Nguyễn Văn An', unit: 'CEO', position: 'CV-GIAM-DOC', shift: 'HC', head: ['DLC', 'CEO'], no: '01' },
  { group: 'CEO-PMO', name: 'Trần Thị Bình', unit: 'CEO', position: 'CV-TRO-LY-PHIEN-DICH', shift: 'HC', no: '02' },
  { group: 'COO', name: 'Lê Văn Cường', unit: 'CEO', position: 'CV-GIAM-DOC-VAN-HANH-NHA-MAY', shift: 'HC', no: '03' },
  { group: 'FIN-HR-HEAD', base: 'FIN-HR', name: 'Đinh Thị Hằng', unit: 'FIN-HR', position: 'CV-TRUONG-PHONG-NHAN-SU', shift: 'HC', head: ['FIN-HR'], takeHead: true, no: '23' },
  { group: 'FIN-HR', name: 'Hồ Văn Tuấn', unit: 'FIN-HR', position: 'CV-HCNS-TONG-HOP', shift: 'HC', no: '17' },
  { group: 'FIN-ACC-HEAD', base: 'FIN-ACC', name: 'Khúc Văn Lâm', unit: 'FIN-ACC', position: 'CV-KE-TOAN-TRUONG', shift: 'HC', head: ['FIN-ACC'], takeHead: true, no: '24' },
  { group: 'FIN-ACC', name: 'Cao Thị Thảo', unit: 'FIN-ACC', position: 'CV-NHAN-VIEN-KE-TOAN', shift: 'HC', no: '16' },
  { group: 'SAL-HEAD', name: 'Mai Thị Quỳnh', unit: 'SAL', position: null, shift: 'HC', head: ['SAL'], no: '14' },
  { group: 'SAL-SALES', name: 'Lý Thị Ngọc', unit: 'SAL', position: null, shift: 'HC', no: '12' },
  { group: 'QA', name: 'Lương Văn Việt', unit: 'QA', position: null, shift: 'BEP', head: ['QA'], no: '19' },
  { group: 'OPS-KIT-HEAD', base: 'OPS-KIT', name: 'Văn Thị Mai', unit: 'OPS-KIT', position: 'CV-QUAN-LY-BEP', shift: 'BEP', head: ['OPS-KIT'], takeHead: true, no: '25' },
  { group: 'OPS-KIT', name: 'Bùi Thị Hoa', unit: 'OPS-KIT', position: 'CV-BEP-CHINH', shift: 'BEP', no: '08' },
  { group: 'OPS-SCM-HEAD', name: 'Đặng Văn Hải', unit: 'OPS-SCM', position: 'CV-QUAN-LY-KHO', shift: 'HC', head: ['OPS-SCM'], no: '07' },
  { group: 'OPS-WH', name: 'Vũ Thị Giang', unit: 'OPS-SCM', position: 'CV-PHU-KHO', shift: 'BEP', no: '06' },
  { group: 'OPS-LOG', name: 'Đỗ Văn Khánh', unit: 'OPS-LOG', position: null, shift: 'BEP', head: ['OPS-LOG'], no: '09' },
  { group: 'OPS-DRV', name: 'Tô Văn Yên', unit: 'OPS-LOG', position: 'CV-LAI-XE', shift: 'BEP', no: '22' },
  { group: 'SEC-HEAD', name: 'Lã Văn Phong', unit: 'SEC', position: null, shift: 'HC', head: ['SEC'], no: '26' },
  { group: 'SEC', name: 'Âu Văn Thắng', unit: 'SEC', position: null, shift: 'HC', no: '27' },
  { group: 'FIN-IT', name: 'Tạ Thị Uyên', unit: 'FIN-IT', position: 'CV-QUAN-LY-DU-LIEU-HE-THONG', shift: 'HC', no: '18' },
].map(r => {
  const no = r.no;
  return { ...r, no, user: 'uat.' + r.group.toLowerCase(), code: 'NV-UAT-' + no, fullName: '[UAT] ' + r.name, phone: '08990000' + no, email: 'uat.' + r.group.toLowerCase() + '@delicare.test' };
});

/** Khách lẻ (D-146 f) – tài khoản RETAIL-2, không gắn nhân viên. */
export const RETAIL = { user: 'uat.khachle', name: '[UAT] Khách lẻ thử', phone: '0899000020', address: '[UAT] Số 1 phố Thử Nghiệm, P. Dịch Vọng, Q. Cầu Giấy, Hà Nội' };

/** ROLE-MULTI-1.5 (D-163 l): tài khoản KIÊM NHIỆM (2 nhóm, có Vai trò chính) – chỉ tài khoản, không gắn nhân viên, không quản trị.
 *  ROLE-2 (D-202 o): bỏ uat.kit-plan (Bếp kiêm Kế hoạch) / uat.wh-scm (Thủ kho kiêm Thu mua) – nhóm Kế hoạch / Mua hàng ngừng. */
export const MULTI = [
  { user: 'uat.acc-hr', groups: ['FIN-ACC', 'FIN-HR'], primary: 'FIN-ACC', note: 'Kế toán kiêm Nhân sự' },
  { user: 'uat.ceo-coo', groups: ['CEO', 'COO'], primary: 'CEO', note: 'Giám đốc kiêm Giám đốc vận hành' },
];
