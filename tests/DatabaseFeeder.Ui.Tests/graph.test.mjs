import { test } from 'node:test';
import assert from 'node:assert/strict';
import { createPlan, rowBounds, buildRequest } from '../../src/DatabaseFeeder.WebApp/wwwroot/plan.js';
import { serializeGraph, parseGraph } from '../../src/DatabaseFeeder.WebApp/wwwroot/graph-file.js';

const property = (name, primaryKey = false) => ({ name, type: 'Guid', primaryKey, generated: false });
const model = { entities: [
  { id: 'User', table: 'Users', properties: [property('Guid', true)] },
  { id: 'Account', table: 'Accounts', properties: [property('Guid', true), property('UserId')] },
  { id: 'Computer', table: 'Computers', properties: [property('Guid', true), property('UserId'), property('AccountId')] }
], relationships: [] };
const graph = () => {
  const plan = createPlan(model);
  for (const table of plan.tables.values()) table.selected = true;
  plan.relationships = [
    { entity: 'Account', foreignKey: 'UserId', parentEntity: 'User', controlsQuantity: true, minChildren: 1, maxChildren: 1 },
    { entity: 'Computer', foreignKey: 'AccountId', parentEntity: 'Account', controlsQuantity: true, minChildren: 2, maxChildren: 5 },
    { entity: 'Computer', foreignKey: 'UserId', parentEntity: 'User', controlsQuantity: false, minChildren: 3, maxChildren: 3 }
  ];
  return plan;
};

test('quantity bounds follow the driving chain, not reference edges', () => {
  const plan = graph();
  assert.deepEqual(rowBounds(plan, 'Computer'), { min: 2000, max: 5000 });
  plan.relationships[1].minChildren = 0;
  assert.deepEqual(rowBounds(plan, 'Computer'), { min: 0, max: 5000 });
});

test('child-only runs retain mappings but use the explicit root count', () => {
  const plan = graph();
  plan.tables.get('User').selected = false;
  plan.tables.get('Account').selected = false;
  plan.tables.get('Computer').rowCount = 17;
  assert.deepEqual(rowBounds(plan, 'Computer'), { min: 17, max: 17 });
  const request = buildRequest(plan, 'target');
  assert.deepEqual(request.tables, [{ entity: 'Computer', rowCount: 17 }]);
  assert.equal(request.relationships.length, 3);
});

test('JSON round-trip preserves selections, ranges, positions and connections', () => {
  const plan = graph();
  plan.tables.get('Account').position = { x: 617, y: 281 };
  plan.tables.get('Computer').selected = false;
  const saved = serializeGraph(plan);
  assert.equal(serializeGraph(parseGraph(saved, model)), saved);
});

test('invalid imports leave the existing plan untouched', () => {
  const plan = graph();
  const before = serializeGraph(plan);
  const invalid = JSON.parse(before);
  invalid.relationships[0].foreignKey = 'Name';
  assert.throws(() => parseGraph(JSON.stringify(invalid), model), /GUID/);
  assert.equal(serializeGraph(plan), before);
  assert.throws(() => parseGraph('{', model), /JSON/);
  invalid.version = 100;
  assert.throws(() => parseGraph(JSON.stringify(invalid), model), /version/);
});

test('duplicate property mappings and quantity parents are rejected', () => {
  const plan = graph();
  plan.relationships.push({ ...plan.relationships[0] });
  assert.throws(() => buildRequest(plan, 'target'), /one relationship/);
  plan.relationships.pop();
  plan.relationships[2].controlsQuantity = true;
  assert.throws(() => buildRequest(plan, 'target'), /one parent/);
});

test('unknown imported tables and invalid ranges are rejected', () => {
  const data = JSON.parse(serializeGraph(graph()));
  data.tables[0].entity = 'Unknown';
  assert.throws(() => parseGraph(JSON.stringify(data), model), /Unknown table/);
  const plan = graph();
  plan.relationships[1].minChildren = 6;
  assert.throws(() => buildRequest(plan, 'target'), /minimum/);
});

test('range values must fit the backend integer contract', () => {
  const plan = graph();
  plan.relationships[1].maxChildren = 2147483648;
  assert.throws(() => buildRequest(plan, 'target'), /2,147,483,647|2147483647/);
});

test('a selected reference must follow the selected quantity chain', () => {
  const plan = graph();
  plan.tables.get('Account').selected = false;
  assert.throws(() => buildRequest(plan, 'target'), /ancestor/);
});
