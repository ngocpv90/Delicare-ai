/* XNK-1.3 (làn B – D-218 h): khối "Bếp nhận lệch" ở Việc kho hôm nay › Xuất cho bếp – dòng bếp nhận lệch > ngưỡng, kho chọn Kho xuất sai / Hao hụt.
 * API: GET MaterialIssue/GetKitchenDiffs?onlyOpen=true · POST MaterialIssue/ResolveKitchenDiff (form: MaterialIssueLineId, Resolution WRONG_ISSUE|LOSS, Reason).
 * Hợp đồng (XNK-1.0): APP.khoKitchenDiff(host, { day, shift, reload }) – kho-work.js (làn A) gọi trong tab Xuất cho bếp; không có dòng lệch → để trống host.
 * XNK-1.0: bản rỗng – làn B viết thân hàm. */
(function () {
  'use strict';
  APP.khoKitchenDiff = function (host) { if (host) host.innerHTML = ''; };
})();
