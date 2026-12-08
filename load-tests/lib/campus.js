import http from 'k6/http';
import { check, fail } from 'k6';

// Shared by the load-test scripts: the base URL, the test-member setup and the summary.
export const baseUrl = __ENV.BASE_URL || 'http://localhost:5080';

const json = { headers: { 'Content-Type': 'application/json' } };

export function authHeaders(token) {
  return { headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${token}` } };
}

// Registers a new member (2FA is off by default for a member) and returns its email and password.
// Needs RateLimiting__RegisterPermitLimit raised when the scripts are run often (default 5 per minute per IP).
export function registerMember(prefix) {
  // crypto is k6's global WebCrypto (no import): a cryptographic random number, same 0..999999 range as before.
  const suffix = crypto.getRandomValues(new Uint32Array(1))[0] % 1e6;
  const email = `${prefix}-${Date.now()}-${suffix}@loadtest.campusmarket.local`;
  const password = 'LoadTest12345';
  const res = http.post(
    `${baseUrl}/api/v1/auth/register`,
    JSON.stringify({ name: `Load test ${prefix}`, email, password, confirmPassword: password }),
    json,
  );
  if (!check(res, { 'setup: register is 201': (r) => r.status === 201 })) {
    fail(`register failed: ${res.status} ${res.body}`);
  }
  return { email, password };
}

export function login(email, password) {
  const res = http.post(`${baseUrl}/api/v1/auth/login`, JSON.stringify({ email, password }), json);
  if (!check(res, { 'setup: login is 200': (r) => r.status === 200 && !!r.json('token') })) {
    fail(`login failed: ${res.status} ${res.body}`);
  }
  return res.json('token');
}

const titles = [
  'Manual Analiza Matematica anul 1', 'Laptop Lenovo ThinkPad T480', 'Calculator stiintific Casio fx-991',
  'Notite Programare Orientata pe Obiecte', 'Halat laborator chimie marimea M', 'Casti Sony WH-1000XM4',
  'Culegere Fizica pentru admitere', 'Monitor Dell 24 inch Full HD', 'Kit Arduino Uno pentru proiecte',
  'Carte Algoritmi Cormen editia 3', 'Mouse Logitech MX Master', 'Ochelari protectie laborator',
];
const categories = ['Textbook', 'Electronics', 'Electronics', 'Notes', 'LabEquipment', 'Electronics',
  'Textbook', 'Electronics', 'Electronics', 'Textbook', 'Electronics', 'LabEquipment'];

// Makes sure there are at least `wanted` published listings, so search has something to filter, sort and page.
// Only the missing ones are created, so a second run adds nothing.
export function ensurePublishedListings(wanted) {
  const total = http.get(`${baseUrl}/api/v1/listings?page=1&pageSize=1&nocache=${Date.now()}`).json('totalCount');
  if (total >= wanted) return;

  const seller = registerMember('seed');
  const params = authHeaders(login(seller.email, seller.password));
  for (let i = total; i < wanted; i++) {
    const k = i % titles.length;
    const created = http.post(`${baseUrl}/api/v1/listings`, JSON.stringify({
      title: `${titles[k]} #${i}`,
      description: 'Anunt creat pentru testele de performanta.',
      category: categories[k],
      condition: i % 2 === 0 ? 'Good' : 'New',
      price: 20 + (i * 7) % 480,
    }), params);
    if (created.status !== 201) fail(`seed create failed: ${created.status} ${created.body}`);
    const published = http.post(`${baseUrl}/api/v1/listings/${created.json('id')}/publish`, null, params);
    if (published.status !== 204) fail(`seed publish failed: ${published.status} ${published.body}`);
  }
}

// The load requests are tagged phase:load (set on the scenario), so the setup requests never count in the
// thresholds or in the numbers below. RPS is the load requests divided by the scenario duration.
export function summarize(name, data, vus, durationSeconds, trendNames) {
  const reqs = data.metrics['http_reqs{phase:load}'];
  const failed = data.metrics['http_req_failed{phase:load}'];
  const rps = reqs ? reqs.values.count / durationSeconds : 0;

  const lines = [`\n${name}: ${vus} VUs, ${durationSeconds} s, ${reqs ? reqs.values.count : 0} requests, ` +
    `${rps.toFixed(1)} req/s, errors ${(100 * (failed ? failed.values.rate : 0)).toFixed(2)}%`];
  for (const trend of trendNames) {
    const m = data.metrics[trend];
    if (!m) continue;
    const v = m.values;
    lines.push(`  ${trend}: p50 ${v.med.toFixed(1)} ms, p95 ${v['p(95)'].toFixed(1)} ms, ` +
      `p99 ${v['p(99)'].toFixed(1)} ms, max ${v.max.toFixed(1)} ms`);
  }
  lines.push('  thresholds:');
  for (const [metric, m] of Object.entries(data.metrics)) {
    for (const [expr, t] of Object.entries(m.thresholds || {})) {
      lines.push(`    ${t.ok ? 'PASS' : 'FAIL'}  ${metric} ${expr}`);
    }
  }

  return {
    stdout: lines.join('\n') + '\n',
    [`load-tests/results/${name}.json`]: JSON.stringify({ name, vus, durationSeconds, rps, metrics: data.metrics }, null, 2),
  };
}
