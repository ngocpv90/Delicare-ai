// ORG-LOC-1 (D-159 e): test bộ tách tọa độ / link Google Maps của hộp "Đặt vị trí" (modules/geo-pick.js – DCGEO).
//   node --test tools/ui-check/geo-parse.test.mjs
import test from 'node:test';
import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
createRequire(import.meta.url)(path.join(here, '../../app-delicare-client/src/assets/delicare/js/modules/geo-pick.js'));
const G = globalThis.DCGEO;

test('tọa độ dán thẳng', () => {
  assert.deepEqual(G.parse('21.0285, 105.8542'), { lat: 21.0285, lng: 105.8542 });
  assert.deepEqual(G.parse(' 20.97154 105.77702 '), { lat: 20.97154, lng: 105.77702 });
  assert.deepEqual(G.parse('(10.8231;106.6297)'), { lat: 10.8231, lng: 106.6297 });
  assert.deepEqual(G.parse('-33.8688, 151.2093'), { lat: -33.8688, lng: 151.2093 });
  assert.equal(G.parse(''), null);
  assert.ok(G.parse('21,0285 105,8542').error, 'dấu phẩy thập phân không nhận');
  assert.ok(G.parse('95, 105').error, 'vĩ độ > 90');
  assert.ok(G.parse('Cổng bếp').error);
});

test('link Google Maps', () => {
  assert.deepEqual(G.parse('https://www.google.com/maps/@20.9715433,105.7770211,17z'), { lat: 20.9715433, lng: 105.7770211 });
  assert.deepEqual(G.parse('https://maps.google.com/?q=21.0285,105.8542'), { lat: 21.0285, lng: 105.8542 });
  assert.deepEqual(G.parse('https://www.google.com/maps/search/?api=1&query=21.0285%2C105.8542'), { lat: 21.0285, lng: 105.8542 });
  assert.deepEqual(G.parse('https://maps.google.com/maps?ll=10.8231,106.6297&z=15'), { lat: 10.8231, lng: 106.6297 });
  // link địa điểm: ưu tiên tọa độ ghim !3d!4d hơn tâm khung nhìn @
  assert.deepEqual(G.parse('https://www.google.com/maps/place/B%E1%BA%BFp/@21.03,105.79,17z/data=!3m1!4b1!4m6!3m5!1s0x0:0x0!8m2!3d21.0368123!4d105.7905456'), { lat: 21.0368123, lng: 105.7905456 });
  assert.match(G.parse('https://maps.app.goo.gl/AbCdEf123').error, /rút gọn/);
  assert.match(G.parse('https://www.google.com/maps/place/Ha+Noi').error, /Không thấy tọa độ/);
});

test('lãnh thổ VN + khoảng cách', () => {
  assert.equal(G.inVN(21.0285, 105.8542), true);
  assert.equal(G.inVN(16.5, 112.0), true, 'Hoàng Sa');
  assert.equal(G.inVN(105.8542, 21.0285), false, 'đảo vĩ / kinh');
  assert.equal(G.inVN(13.75, 100.5), false, 'Bangkok');
  const d = G.distance(21.0285, 105.8542, 21.0295, 105.8542);
  assert.ok(d > 110 && d < 112, 'xấp xỉ 111 m: ' + d);
  assert.equal(G.mapsUrl(21.0285, 105.8542), 'https://www.google.com/maps?q=21.0285,105.8542');
});
