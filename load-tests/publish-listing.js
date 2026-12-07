import http from 'k6/http';
import { check } from 'k6';
import { authHeaders, baseUrl, login, registerMember, summarize } from './lib/campus.js';

// The whole "sell something" flow of one seller: create the draft, add one small photo (12 KB JPEG, the
// same one the e2e tests use), publish. Every iteration is one new published listing. The photo goes in
// before the publish, so no generated image is queued for the listing.
// The token lasts 15 minutes (Jwt:ExpiresMinutes), much longer than the run.
const VUS = 10;
const DURATION = 30;

export const options = {
  scenarios: {
    publish_listing: { executor: 'constant-vus', vus: VUS, duration: `${DURATION}s`, tags: { phase: 'load' } },
  },
  summaryTrendStats: ['avg', 'med', 'p(95)', 'p(99)', 'max'],
  thresholds: {
    'http_req_failed{phase:load}': ['rate<0.01'],
    'http_req_duration{step:create}': ['p(95)<300'],
    'http_req_duration{step:photo}': ['p(95)<800'],
    'http_req_duration{step:publish}': ['p(95)<500'],
    'http_reqs{phase:load}': ['rate>15'],
  },
};

const photo = open('../frontend/e2e/fixtures/listing-photo.jpg', 'b');

export function setup() {
  const seller = registerMember('publish');
  return { token: login(seller.email, seller.password) };
}

export default function ({ token }) {
  const params = authHeaders(token);

  const created = http.post(`${baseUrl}/api/v1/listings`, JSON.stringify({
    title: `Manual Baze de date, VU ${__VU} iteratia ${__ITER}`,
    description: 'Manual folosit un semestru, fara insemnari.',
    category: 'Textbook',
    condition: 'Good',
    price: 45,
  }), { ...params, tags: { step: 'create', name: 'POST /api/v1/listings' } });
  if (!check(created, { 'create is 201': (r) => r.status === 201 })) return;
  const id = created.json('id');

  const uploaded = http.post(
    `${baseUrl}/api/v1/listings/${id}/photos`,
    { file: http.file(photo, 'listing-photo.jpg', 'image/jpeg') },
    { headers: { Authorization: `Bearer ${token}` }, tags: { step: 'photo', name: 'POST /api/v1/listings/{id}/photos' } },
  );
  check(uploaded, { 'photo is 201': (r) => r.status === 201 });

  const published = http.post(`${baseUrl}/api/v1/listings/${id}/publish`, null,
    { ...params, tags: { step: 'publish', name: 'POST /api/v1/listings/{id}/publish' } });
  check(published, { 'publish is 204': (r) => r.status === 204 });
}

export function handleSummary(data) {
  return summarize('publish-listing', data, VUS, DURATION, [
    'http_req_duration{step:create}', 'http_req_duration{step:photo}', 'http_req_duration{step:publish}',
  ]);
}
