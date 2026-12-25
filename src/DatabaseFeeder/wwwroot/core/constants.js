/**
 * Shared constants: the enum values the API uses, API paths, defaults, graph card layout and zoom limits.
 * Link hues start at LinkHue.Start and are spread around the colour wheel by the golden angle.
 */
export const RelationshipKind = { Quantity: 'quantity', Ancestor: 'ancestor', Random: 'random', Existing: 'existing' };

/** Short name of each kind, for the relationship list and the graph tooltip. */
export const RelationshipLabel = {
  [RelationshipKind.Quantity]: 'Generated parent · children per row',
  [RelationshipKind.Ancestor]: 'Generated parent · same as its chain',
  [RelationshipKind.Random]: 'Generated parent · random row',
  [RelationshipKind.Existing]: 'Existing parent · random row'
};

export const RunStatus = { Running: 'running', Completed: 'completed', Cancelled: 'cancelled', Failed: 'failed' };
export const RunMode = { Generate: 'generate', Empty: 'empty' };
export const RunPhase = { Deleting: 'deleting', Inserting: 'inserting' };

export const ApiPath = {
  Root: 'api',
  Model: 'model',
  Databases: 'databases',
  Graph: 'graph',
  Run: 'run',
  CancelRun: 'run/cancel'
};

export const GRAPH_DOWNLOAD_NAME = 'database-feeder.graph.json';
export const DEFAULT_ROW_COUNT = 1000;
export const DEFAULT_CHILDREN_PER_PARENT = 3;
export const POLL_INTERVAL_MS = 1000;
export const CONFIRM_MS = 3000;
export const SAVED_FEEDBACK_MS = 1500;
export const GUID_TYPE = 'Guid';

export const CardLayout = {
  Columns: 4,
  Margin: 40,
  ColumnWidth: 280,
  RowHeight: 300,
  CanvasPadding: 80,
  CardWidth: 300,
  MinimumCurveBend: 50
};

export const Zoom = { Min: 0.4, Max: 1.6, Step: 0.1, Default: 1 };

export const LinkHue = { Start: 210, Step: 137.5, RedFrom: 345, RedTo: 15 };
