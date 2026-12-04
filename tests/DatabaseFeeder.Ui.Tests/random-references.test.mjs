import { test } from 'node:test';
import assert from 'node:assert/strict';
import { createPlan, buildRequest, rowBounds } from '../../src/DatabaseFeeder.WebApp/wwwroot/plan.js';
import { serializeGraph, parseGraph } from '../../src/DatabaseFeeder.WebApp/wwwroot/graph-file.js';
const prop = (name, primaryKey = false) => ({ name, type: 'Guid', primaryKey, generated: false });
const model = { entities: [
 { id: 'Order', table: 'Orders', properties: [prop('Guid', true)] },
 { id: 'Product', table: 'Products', properties: [prop('Guid', true)] },
 { id: 'Line', table: 'OrderLines', properties: [prop('Guid', true), prop('OrderId'), prop('ProductId')] }
] };
function plan() {
 const p=createPlan(model);
 for(const table of p.tables.values()) {table.selected=true;table.rowCount=10;}
 p.relationships=[
 {entity:'Line',foreignKey:'OrderId',parentEntity:'Order',controlsQuantity:true,minChildren:2,maxChildren:3},
 {entity:'Line',foreignKey:'ProductId',parentEntity:'Product',controlsQuantity:false,minChildren:3,maxChildren:3,referenceMode:'random'}];
 return p;
}
test('independent generated products do not multiply order-line quantities',()=>{
 const p=plan(); assert.equal(buildRequest(p,'target').relationships[1].referenceMode,'random');
 assert.deepEqual(rowBounds(p,'Line'),{min:20,max:30});
});
test('random-only reference keeps the child root count',()=>{
 const p=plan();p.relationships.shift();assert.doesNotThrow(()=>buildRequest(p,'target'));
 assert.deepEqual(rowBounds(p,'Line'),{min:10,max:10});
});
test('random references survive JSON round-trip',()=>{
 const restored=parseGraph(serializeGraph(plan()),model);
 assert.equal(buildRequest(restored,'target').relationships[1].referenceMode,'random');
});
test('random assignment to an ancestor is rejected to preserve ownership',()=>{
 const p=plan();p.relationships[1].parentEntity='Order';
 assert.throws(()=>buildRequest(p,'target'),/ancestor|ownership/);
});
test('unknown reference modes are rejected',()=>{
 const p=plan();p.relationships[1].referenceMode='anything';
 assert.throws(()=>buildRequest(p,'target'),/mode|assignment/i);
});
