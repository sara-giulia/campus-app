import http from 'k6/http';
import { check } from 'k6';
import { baseUrl, registerMember, summarize } from './lib/campus.js';

// POST /api/v1/auth/login for one test member created in setup (2FA is off for a new member, so every
// login returns the tokens at once). The login limit is 5 per minute per IP by default and every k6 request
// comes from one IP: run the API with RateLimiting__LoginPermitLimit raised (see LOAD-TESTS.md), otherwise
// almost every request is 429.
const VUS = 20;
const DURATION = 30;

export const options = {
  scenarios: {
    login: { executor: 'constant-vus', vus: VUS, duration: `${DURATION}s`, tags: { phase: 'load' } },
  },
  summaryTrendStats: ['avg', 'med', 'p(95)', 'p(99)', 'max'],
  thresholds: {
    'http_req_failed{phase:load}': ['rate<0.01'],
    // The password check is PBKDF2 (ASP.NET Core Identity hasher), slow on purpose.
    'http_req_duration{phase:load}': ['p(95)<800'],
    'http_reqs{phase:load}': ['rate>20'],
  },
};

export function setup() {
  return registerMember('login');
}

export default function (member) {
  const res = http.post(
    `${baseUrl}/api/v1/auth/login`,
    JSON.stringify({ email: member.email, password: member.password }),
    { headers: { 'Content-Type': 'application/json' } },
  );
  check(res, {
    'status is 200': (r) => r.status === 200,
    'has a token (no 2FA)': (r) => r.status === 200 && !!r.json('token'),
  });
}

export function handleSummary(data) {
  return summarize('login', data, VUS, DURATION, ['http_req_duration{phase:load}']);
}
