import { test } from 'node:test';
import assert from 'node:assert/strict';
import { createPlan, rowBounds, buildRequest, defaultKind, isActive, ancestorPath } from '../../src/DatabaseFeeder/wwwroot/core/plan.js';
import { toGraphFile, fromGraphFile } from '../../src/DatabaseFeeder/wwwroot/core/graph-file.js';
import { RelationshipKind, RunMode } from '../../src/DatabaseFeeder/wwwroot/core/constants.js';

const property = (name, primaryKey = false) => ({ name, type: 'Guid', primaryKey, generated: false });
const model = { entities: [
  { id: 'User', table: 'Users', properties: [property('Guid', true)] },
  { id: 'Account', table: 'Accounts', properties: [property('Guid', true), property('UserId')] },
  { id: 'Computer', table: 'Computers', properties: [property('Guid', true), property('UserId'), property('AccountId')] },
  { id: 'Product', table: 'Products', properties: [property('Guid', true)] }
] };

const graph = () => {
  const plan = createPlan(model);
  for (const table of plan.tables.values()) table.selected = true;
  plan.relationships = [
    { entity: 'Account', foreignKey: 'UserId', parentEntity: 'User', kind: RelationshipKind.Quantity, minChildren: 1, maxChildren: 1 },
    { entity: 'Computer', foreignKey: 'AccountId', parentEntity: 'Account', kind: RelationshipKind.Quantity, minChildren: 2, maxChildren: 5 },
    { entity: 'Computer', foreignKey: 'UserId', parentEntity: 'User', kind: RelationshipKind.Ancestor, minChildren: 3, maxChildren: 3 }
  ];
  return plan;
};

test('quantity bounds follow the driving chain, not reference edges', () => {
  const plan = graph();
  assert.deepEqual(rowBounds(plan, 'Computer'), { min: 2000, max: 5000 });
  plan.relationships[1].minChildren = 0;
  assert.deepEqual(rowBounds(plan, 'Computer'), { min: 0, max: 5000 });
});

test('child-only runs keep mappings but use the explicit row count', () => {
  const plan = graph();
  plan.tables.get('User').selected = false;
  plan.tables.get('Account').selected = false;
  plan.tables.get('Product').selected = false;
  plan.tables.get('Computer').rowCount = 17;
  assert.deepEqual(rowBounds(plan, 'Computer'), { min: 17, max: 17 });
  const request = buildRequest(plan, 'target');
  assert.deepEqual(request.tables, [{ entity: 'Computer', rowCount: 17 }]);
  assert.equal(request.relationships.length, 3);
  assert.equal(request.mode, RunMode.Generate);
  assert.equal(buildRequest(plan, 'target', false, RunMode.Empty).mode, RunMode.Empty);
});

test('save then load preserves selections, ranges, positions and relationships', () => {
  const plan = graph();
  plan.tables.get('Account').position = { x: 617, y: 281 };
  plan.tables.get('Computer').selected = false;
  const saved = toGraphFile(plan);
  assert.deepEqual(toGraphFile(fromGraphFile(saved, model)), saved);
});

test('tables removed from the model are dropped from a saved graph', () => {
  const saved = toGraphFile(graph());
  const smaller = { entities: model.entities.filter(entity => entity.id !== 'Account') };
  const plan = fromGraphFile(saved, smaller);
  assert.equal(plan.tables.has('Account'), false);
  assert.deepEqual(plan.relationships.map(edge => edge.foreignKey), ['UserId']);
});

test('new connections default to quantity, then ancestor, then random', () => {
  const plan = graph();
  plan.relationships = plan.relationships.slice(0, 2);
  assert.equal(defaultKind(plan, 'Product', 'User'), RelationshipKind.Quantity);
  assert.equal(defaultKind(plan, 'Computer', 'User'), RelationshipKind.Ancestor);
  assert.equal(defaultKind(plan, 'Computer', 'Product'), RelationshipKind.Random);
});

test('a table linked to itself picks a random row and keeps its own row count', () => {
  const plan = graph();
  assert.equal(defaultKind(plan, 'User', 'User'), RelationshipKind.Random);

  const self = { entity: 'Account', foreignKey: 'ParentId', parentEntity: 'Account', kind: RelationshipKind.Random };
  plan.relationships.push(self);
  assert.deepEqual(rowBounds(plan, 'Account'), { min: 1000, max: 1000 });
  assert.equal(ancestorPath(plan, plan.relationships[0]), undefined);
});

test('circular quantity links do not hang the page', () => {
  const plan = graph();
  plan.relationships.push({ entity: 'User', foreignKey: 'AccountId', parentEntity: 'Account', kind: RelationshipKind.Quantity, minChildren: 1, maxChildren: 1 });
  assert.deepEqual(rowBounds(plan, 'User'), { min: 1000, max: 1000 });
  assert.equal(defaultKind(plan, 'Computer', 'Product'), RelationshipKind.Random);
});

test('existing-rows links apply only while the parent table is unselected', () => {
  const plan = createPlan({ entities: [{ id: 'Order', properties: [] }, { id: 'Customer', properties: [] }] });
  const edge = { entity: 'Order', foreignKey: 'CustomerId', parentEntity: 'Customer', kind: RelationshipKind.Existing };

  plan.tables.get('Order').selected = true;
  assert.equal(isActive(plan, edge), true);

  plan.tables.get('Customer').selected = true;
  assert.equal(isActive(plan, edge), false);
  assert.equal(isActive(plan, { ...edge, kind: RelationshipKind.Random }), true);
});
