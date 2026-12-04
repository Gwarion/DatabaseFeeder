export const RelationshipKind = { Quantity: 'quantity', Ancestor: 'ancestor', Random: 'random' };

export const RelationshipLabel = {
  [RelationshipKind.Quantity]: 'Children per parent',
  [RelationshipKind.Ancestor]: 'Ancestor reference',
  [RelationshipKind.Random]: 'Random generated parent'
};

export const FinishedRunStatuses = ['completed', 'cancelled', 'failed'];

export const ApiPath = {
  Root: 'api/feeder',
  Model: 'model',
  Databases: 'databases',
  Graph: 'graph',
  Runs: 'runs',
  run: id => `runs/${id}`,
  cancelRun: id => `runs/${id}/cancel`
};

export const GRAPH_DOWNLOAD_NAME = 'database-feeder.graph.json';
export const DEFAULT_ROW_COUNT = 1000;
export const DEFAULT_CHILDREN_PER_PARENT = 3;
export const POLL_INTERVAL_MS = 1000;
export const GUID_TYPE = 'Guid';

export const CardLayout = {
  Columns: 4, Margin: 40, ColumnWidth: 280, RowHeight: 300, CanvasPadding: 80, CardWidth: 300, MinimumCurveBend: 70
};
