import http from 'k6/http';
import { check } from 'k6';
import { baseUrl, ensurePublishedListings, summarize } from './lib/campus.js';

// What a student does on the search page: a text search, sometimes a category, a price range, a sort and a page.
// Every request has a unique "nocache" value, so the output cache (which varies by every query parameter)
// never answers: each request runs the full search (words + meaning) on PostgreSQL.
const VUS = 20;
const DURATION = 30;

export const options = {
  scenarios: {
    search_filtered: { executor: 'constant-vus', vus: VUS, duration: `${DURATION}s`, tags: { phase: 'load' } },
  },
  summaryTrendStats: ['avg', 'med', 'p(95)', 'p(99)', 'max'],
  thresholds: {
    'http_req_failed{phase:load}': ['rate<0.01'],
    'http_req_duration{phase:load}': ['p(95)<500'],
    'http_reqs{phase:load}': ['rate>50'],
  },
};

const terms = ['laptop', 'manual', 'calculator', 'notite', 'casti', 'monitor', 'arduino', 'algoritmi', 'fizica', 'halat'];
const categories = ['', '', '', 'Textbook', 'Electronics', 'Notes', 'LabEquipment'];
const sorts = ['relevance', 'newest', 'price_asc', 'price_desc'];

export function setup() {
  ensurePublishedListings(Number(__ENV.SEED_LISTINGS || 200));
}

export default function () {
  const i = __VU * 7919 + __ITER;
  let url = `${baseUrl}/api/v1/listings?search=${terms[i % terms.length]}&sort=${sorts[i % sorts.length]}` +
    `&page=${1 + (i % 2)}&pageSize=20&nocache=${__VU}-${__ITER}`;
  const category = categories[i % categories.length];
  if (category) url += `&category=${category}`;
  if (i % 3 === 0) url += '&minPrice=10&maxPrice=400';

  const res = http.get(url, { tags: { name: 'GET /api/v1/listings?search' } });
  check(res, { 'status is 200': (r) => r.status === 200 });
}

export function handleSummary(data) {
  return summarize('search-filtered', data, VUS, DURATION, ['http_req_duration{phase:load}']);
}
