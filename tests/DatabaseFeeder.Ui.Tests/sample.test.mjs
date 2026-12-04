import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { parseGraph } from '../../src/DatabaseFeeder.WebApp/wwwroot/graph-file.js';
import { buildRequest, rowBounds } from '../../src/DatabaseFeeder.WebApp/wwwroot/plan.js';

test('shipped ownership graph describes consistent quantities and selected tables', async () => {
  const saved = await readFile(new URL('../../samples/ownership.graph.json', import.meta.url), 'utf8');
  const data = JSON.parse(saved);
  const model = { entities: data.tables.map(table => ({
    id: table.entity, table: table.entity.split('.').at(-1),
    properties: [{ name: 'Guid', type: 'Guid', primaryKey: true },
      ...data.relationships.filter(edge => edge.entity === table.entity).map(edge => ({ name: edge.foreignKey, type: 'Guid', primaryKey: false }))]
  })) };
  const graph = parseGraph(saved, model);
  assert.deepEqual(rowBounds(graph, 'DatabaseFeeder.Mock.Computer'), { min: 2000, max: 5000 });
  assert.equal(buildRequest(graph, 'target').tables.length, 3);
});
