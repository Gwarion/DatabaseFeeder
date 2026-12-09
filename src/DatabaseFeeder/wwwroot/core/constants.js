/**
 * Shared constants: the enum values the API uses, API paths, defaults, graph card layout and zoom limits.
 * Link hues start at LinkHue.Start and are spread around the colour wheel by the golden angle.
 */
export const RelationshipKind = { Quantity: 'quantity', Ancestor: 'ancestor', Random: 'random', Existing: 'existing' };

export const RelationshipText = {
  [RelationshipKind.Quantity]: {
    label: 'Generated parent · children per row',
    description: 'Each generated parent row gets between Minimum and Maximum rows of this table. This sets the table\'s row count.'
  },
  [RelationshipKind.Ancestor]: {
    label: 'Generated parent · same ancestor',
    description: 'Points to the row its quantity chain comes from, so ownership stays consistent (Computer.UserId follows Account.UserId).'
  },
  [RelationshipKind.Random]: {
    label: 'Generated parent · random row',
    description: 'Points to a random row generated for the parent in this run. This table keeps its own row count.'
  },
  [RelationshipKind.Existing]: {
    label: 'Existing parent · random row',
    description: 'Points to a random row already in the parent table. The parent is read from the database, not generated.'
  }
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

export const LinkHue = { Start: 210, Step: 137.5 };
