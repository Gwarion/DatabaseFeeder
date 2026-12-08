/** The page's shared state: the EF model, the plan being edited, the open table and link, and whether a run is going. */
import { createPlan } from './core/plan.js';

export const state = {
  model: { entities: [] },
  plan: createPlan({ entities: [] }),
  active: null,
  edge: null,
  running: false
};
