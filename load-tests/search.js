import http from 'k6/http';
import { check } from 'k6';
import { baseUrl, ensurePublishedListings, summarize } from './lib/campus.js';

// The home page list: always the same URL, so after the first request it is served from the output cache
// (GetListingsEndpoint, 30 s). This is the cheapest path of search; search-filtered.js is the expensive one.
const VUS = 20;
const DURATION = 30;

export const options = {
  scenarios: {
    search_cached: { executor: 'constant-vus', vus: VUS, duration: `${DURATION}s`, tags: { phase: 'load' } },
  },
  summaryTrendStats: ['avg', 'med', 'p(95)', 'p(99)', 'max'],
  thresholds: {
    'http_req_failed{phase:load}': ['rate<0.01'],
    'http_req_duration{phase:load}': ['p(95)<100'],
    // k6 averages this over the whole run (setup included), so it is a floor, not the RPS in the report.
    'http_reqs{phase:load}': ['rate>500'],
  },
};

export function setup() {
  ensurePublishedListings(Number(__ENV.SEED_LISTINGS || 200));
}

export default function () {
  const res = http.get(`${baseUrl}/api/v1/listings?page=1&pageSize=20`);
  check(res, { 'status is 200': (r) => r.status === 200 });
}

export function handleSummary(data) {
  return summarize('search-cached', data, VUS, DURATION, ['http_req_duration{phase:load}']);
}
