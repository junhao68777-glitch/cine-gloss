CREATE TABLE request_trace (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  kind TEXT NOT NULL CHECK (kind IN ('batch','series')),
  revision_id INTEGER REFERENCES translation_revision(id) ON DELETE CASCADE,
  series_key TEXT,
  batch_key TEXT,
  batch_label TEXT,
  first_cue INTEGER,
  last_cue INTEGER,
  attempt INTEGER NOT NULL,
  is_repair INTEGER NOT NULL,
  outcome TEXT NOT NULL,
  bytes INTEGER NOT NULL,
  created_utc INTEGER NOT NULL
);
CREATE INDEX ix_request_trace_revision ON request_trace(revision_id, first_cue);
CREATE INDEX ix_request_trace_series ON request_trace(series_key, id) WHERE kind = 'series';
