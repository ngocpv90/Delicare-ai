/* PWA-1: service worker của ứng dụng nội bộ DELI-CARE.
 * CỐ Ý không có trình xử lý "fetch" và không lưu đệm tệp: mọi yêu cầu đi thẳng lên máy chủ như cũ
 * (engine assets/delicare không có mã băm trong tên – lưu đệm ở đây sẽ giữ bản cũ sau khi triển khai).
 * Việc của tệp này: cho phép cài lên màn hình chính và nhận thông báo đẩy (đợt 2 – Firebase gửi theo chuẩn Web Push). */
self.addEventListener('install', () => self.skipWaiting());
self.addEventListener('activate', e => e.waitUntil(self.clients.claim()));

// Thông báo đẩy: nội dung dạng { title, body, url, tag } (hoặc bọc trong notification / data của FCM).
self.addEventListener('push', e => {
  let p = {};
  try { p = e.data ? e.data.json() : {}; } catch (_) { p = { body: e.data ? e.data.text() : '' }; }
  const n = Object.assign({}, p.notification || {}, p.data || {}, p.title || p.body ? p : {});
  e.waitUntil(self.registration.showNotification(n.title || 'DELI-CARE', {
    body: n.body || '',
    icon: '/icons/icon-192.png',
    badge: '/icons/icon-192.png',
    tag: n.tag || undefined,
    // PUSH-6: tin khẩn nằm lại trên màn hình tới khi bấm (máy tính); mỗi tin một tag riêng nên tin sau không đè mất tin trước.
    requireInteraction: n.urgent === '1',
    timestamp: Date.now(),
    data: { url: n.url || '/index.html#/quan-tri/home' },
  }));
});

// Bấm thông báo → mở đúng màn cần xử lý (dùng lại cửa sổ đang mở nếu có).
self.addEventListener('notificationclick', e => {
  e.notification.close();
  const url = (e.notification.data && e.notification.data.url) || '/index.html#/quan-tri/home';
  e.waitUntil(self.clients.matchAll({ type: 'window', includeUncontrolled: true }).then(list => {
    const w = list.find(c => 'focus' in c);
    if (w) { w.navigate && w.navigate(url); return w.focus(); }
    return self.clients.openWindow(url);
  }));
});
