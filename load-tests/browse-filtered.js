import http from 'k6/http';
import { check } from 'k6';
import { baseUrl, ensurePublishedListings, summarize } from './lib/campus.js';

// What a student does when browsing without typing a search: sometimes a category, a price range, a sort and a page.
// Every request has a unique "nocache" value, so the output cache (which varies by every query parameter)
// never answers: each request filters, sorts, counts and pages the listings.
const VUS = 20;
const DURATION = 30;

export const options = {
  scenarios: {
    browse_filtered: { executor: 'constant-vus', vus: VUS, duration: `${DURATION}s`, tags: { phase: 'load' } },
  },
  summaryTrendStats: ['avg', 'med', 'p(95)', 'p(99)', 'max'],
  thresholds: {
    'http_req_failed{phase:load}': ['rate<0.01'],
    'http_req_duration{phase:load}': ['p(95)<500'],
    'http_reqs{phase:load}': ['rate>50'],
  },
};

const categories = ['', '', '', 'Textbook', 'Electronics', 'Notes', 'LabEquipment'];
const sorts = ['', 'newest', 'price_asc', 'price_desc'];

export function setup() {
  ensurePublishedListings(Number(__ENV.SEED_LISTINGS || 200));
}

export default function () {
  const i = __VU * 7919 + __ITER;
  let url = `${baseUrl}/api/v1/listings?page=${1 + (i % 5)}&pageSize=20&nocache=${__VU}-${__ITER}`;
  const sort = sorts[i % sorts.length];
  if (sort) url += `&sort=${sort}`;
  const category = categories[i % categories.length];
  if (category) url += `&category=${category}`;
  if (i % 3 === 0) url += '&minPrice=10&maxPrice=400';

  const res = http.get(url, { tags: { name: 'GET /api/v1/listings?filters' } });
  check(res, { 'status is 200': (r) => r.status === 200 });
}

export function handleSummary(data) {
  return summarize('browse-filtered', data, VUS, DURATION, ['http_req_duration{phase:load}']);
}
