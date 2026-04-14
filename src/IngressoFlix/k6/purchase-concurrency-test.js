/**
 * IngressoFlix — Teste de Concorrência: Compra de Ingressos
 *
 * Objetivo: validar que APENAS UM usuário consegue comprar o mesmo assento
 *           quando N usuários tentam ao mesmo tempo.
 *
 * Critérios de aceite:
 *   - Exatamente 1 compra bem-sucedida (201) por assento
 *   - Todas as outras retornam 409 Conflict
 *   - Zero erros 500
 *
 * Uso:
 *   k6 run --env EVENT_ID=<uuid> --env SEAT_ID=<uuid> k6/purchase-concurrency-test.js
 */
import http from 'k6/http';
import { check } from 'k6';
import { Counter } from 'k6/metrics';
import { uuidv4 } from 'https://jslib.k6.io/k6-utils/1.4.0/index.js';

const successCount  = new Counter('purchase_success');
const conflictCount = new Counter('purchase_conflict');
const errorCount    = new Counter('purchase_error');

const BASE_URL = __ENV.BASE_URL || 'http://localhost:5000';
const EVENT_ID = __ENV.EVENT_ID || 'CONFIGURE-EVENT-ID';
const SEAT_ID  = __ENV.SEAT_ID  || 'CONFIGURE-SEAT-ID';

export const options = {
  // 20 VUs tentam comprar o MESMO assento simultaneamente
  scenarios: {
    concurrent_purchase: {
      executor: 'shared-iterations',
      vus: 20,
      iterations: 20,
      maxDuration: '30s',
    },
  },
  thresholds: {
    // Exatamente 1 sucesso e 19 conflitos esperados
    'purchase_success':  ['count==1'],
    'purchase_conflict': ['count>=19'],  // mínimo 19 conflitos
    'purchase_error':    ['count==0'],   // zero erros 500
    'http_req_failed':   ['rate==0'],
  },
};

export default function () {
  const idempotencyKey = uuidv4(); // cada VU tem chave única

  const payload = JSON.stringify({
    eventId:   EVENT_ID,
    seatId:    SEAT_ID,
    buyerEmail: `user${__VU}@test.com`,
    buyerName:  `Comprador ${__VU}`,
  });

  const res = http.post(
    `${BASE_URL}/api/v1/tickets/purchase`,
    payload,
    {
      headers: {
        'Content-Type':    'application/json',
        'Idempotency-Key': idempotencyKey,
      },
      // 409 é esperado neste teste de concorrência (somente 1 compra deve vencer)
      responseCallback: http.expectedStatuses(201, 409),
    },
  );

  if (res.status === 201) {
    successCount.add(1);
    check(res, {
      'purchase returned ticket':  (r) => JSON.parse(r.body).ticketId !== undefined,
      'purchase returned qrCode':  (r) => JSON.parse(r.body).qrCode !== undefined,
    });
  } else if (res.status === 409) {
    conflictCount.add(1);
    check(res, {
      'conflict has error message': (r) => r.body.length > 0,
    });
  } else {
    errorCount.add(1);
    console.error(`Unexpected status: ${res.status} - ${res.body}`);
  }
}

export function teardown() {
  console.log(`\n🎟️  Resultado do teste de concorrência:`);
  console.log(`   ✅ Compras bem-sucedidas: deve ser = 1`);
  console.log(`   🚫 Conflitos (409):       deve ser >= 19`);
  console.log(`   ❌ Erros (5xx):           deve ser = 0`);
}

