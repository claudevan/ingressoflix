/**
 * IngressoFlix — Teste de Performance: Listagem e Busca de Eventos
 *
 * Cenários:
 *   - smoke:  5 usuários/10s  → valida que a API está respondendo
 *   - load:   ramp até 100 VUs por 3 min → carga sustentada
 *   - stress: ramp até 300 VUs → encontra ponto de ruptura
 *
 * Thresholds (critérios de aceite):
 *   - P95 de latência < 200ms
 *   - Taxa de erros < 1%
 *   - P99 < 500ms
 *
 * Uso:
 *   k6 run --env SCENARIO=smoke k6/events-load-test.js
 *   k6 run --env SCENARIO=load  k6/events-load-test.js
 */
import http from 'k6/http';
import { check, sleep } from 'k6';
import { Rate, Trend } from 'k6/metrics';
import { randomItem } from 'https://jslib.k6.io/k6-utils/1.4.0/index.js';

// ── Métricas customizadas ─────────────────────────────────────────────────────
const errorRate      = new Rate('error_rate');
const cacheHitTrend  = new Trend('cache_hit_latency_ms');
const cacheMissTrend = new Trend('cache_miss_latency_ms');

// ── Configuração base ─────────────────────────────────────────────────────────
const BASE_URL = __ENV.BASE_URL || 'http://localhost:5000';

const SCENARIOS = {
  smoke: {
    executor: 'constant-vus',
    vus: 5,
    duration: '10s',
  },
  load: {
    executor: 'ramping-vus',
    startVUs: 0,
    stages: [
      { duration: '30s', target: 50  },
      { duration: '2m',  target: 100 },
      { duration: '30s', target: 0   },
    ],
  },
  stress: {
    executor: 'ramping-vus',
    startVUs: 0,
    stages: [
      { duration: '1m',  target: 100 },
      { duration: '2m',  target: 300 },
      { duration: '30s', target: 0   },
    ],
  },
};

const SELECTED = __ENV.SCENARIO || 'smoke';

export const options = {
  scenarios: { [SELECTED]: SCENARIOS[SELECTED] },
  thresholds: {
    // ✅ SLA principal: P95 < 200ms
    'http_req_duration{scenario:list_events}': ['p(95)<200', 'p(99)<500'],
    'http_req_duration{scenario:search_events}': ['p(95)<200', 'p(99)<500'],
    'error_rate': ['rate<0.01'],
    'http_req_failed': ['rate<0.01'],
  },
};

// ── Termos de busca para simular erros de digitação ───────────────────────────
const searchTerms = [
  'show', 'shov', 'teatro', 'teetro', 'musica', 'muzica',
  'rock', 'rook', 'jazz', 'jazz', 'stand up', 'standap',
];

// ── Cenário principal ─────────────────────────────────────────────────────────
export default function () {
  // 70% listagem, 30% busca
  if (Math.random() < 0.7) {
    listEvents();
  } else {
    searchEvents();
  }
  sleep(0.5);
}

function listEvents() {
  const page     = Math.floor(Math.random() * 5) + 1;
  const pageSize = randomItem([10, 20, 50]);

  const res = http.get(`${BASE_URL}/api/v1/events?page=${page}&pageSize=${pageSize}`, {
    tags: { scenario: 'list_events' },
  });

  const ok = check(res, {
    'list status 200':      (r) => r.status === 200,
    'list has items':       (r) => JSON.parse(r.body).items?.length >= 0,
    'list has totalCount':  (r) => JSON.parse(r.body).totalCount !== undefined,
    'latency < 200ms':      (r) => r.timings.duration < 200,
  });

  errorRate.add(!ok);

  // Detecta cache hit por latência (heurística)
  if (res.timings.duration < 20) {
    cacheHitTrend.add(res.timings.duration);
  } else {
    cacheMissTrend.add(res.timings.duration);
  }
}

function searchEvents() {
  const term = randomItem(searchTerms);
  const res  = http.get(
    `${BASE_URL}/api/v1/events/search?term=${encodeURIComponent(term)}&limit=20`,
    { tags: { scenario: 'search_events' } },
  );

  const ok = check(res, {
    'search status 200':      (r) => r.status === 200,
    'search has results':     (r) => JSON.parse(r.body).results !== undefined,
    'search latency < 200ms': (r) => r.timings.duration < 200,
  });

  errorRate.add(!ok);
}

