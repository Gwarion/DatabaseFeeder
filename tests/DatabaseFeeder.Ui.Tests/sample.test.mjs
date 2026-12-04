import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { fromGraphFile } from '../../src/DatabaseFeeder.WebApp/wwwroot/graph-file.js';
import { buildRequest, rowBounds } from '../../src/DatabaseFeeder.WebApp/wwwroot/plan.js';

const load = async name => {
  const data = JSON.parse(await readFile(new URL(`../../samples/${name}`, import.meta.url), 'utf8'));
  const model = { entities: data.tables.map(table => ({ id: table.entity, table: table.entity.split('.').at(-1), properties: [] })) };
  return fromGraphFile(data, model);
};

test('shipped ownership graph: one account per user and 2 to 5 computers per account', async () => {
  const graph = await load('ownership.graph.json');
  assert.deepEqual(rowBounds(graph, 'DatabaseFeeder.Mock.Computer'), { min: 2000, max: 5000 });
  assert.equal(buildRequest(graph, 'target').tables.length, 3);
});

test('shipped orders graph parses', async () => {
  const graph = await load('orders-products.graph.json');
  assert.ok(graph.relationships.some(edge => edge.kind === 'random'));
});
