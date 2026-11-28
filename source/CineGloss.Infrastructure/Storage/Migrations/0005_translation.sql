CREATE TABLE translation_revision (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  source_hash TEXT NOT NULL,
  profile_fingerprint TEXT NOT NULL,
  cache_key TEXT NOT NULL,
  glossary_series_key TEXT,
  glossary_revision INTEGER,
  state TEXT NOT NULL CHECK (state IN ('building','ready','superseded')),
  cue_count INTEGER NOT NULL,
  created_utc INTEGER NOT NULL,
  completed_utc INTEGER
);

CREATE UNIQUE INDEX ux_translation_revision_ready
  ON translation_revision(cache_key) WHERE state = 'ready';

CREATE UNIQUE INDEX ux_translation_revision_building
  ON translation_revision(cache_key) WHERE state = 'building';

CREATE INDEX ix_translation_revision_source
  ON translation_revision(source_hash, state, completed_utc DESC);

CREATE TABLE cue_result (
  revision_id INTEGER NOT NULL REFERENCES translation_revision(id) ON DELETE CASCADE,
  cue_index INTEGER NOT NULL,
  translation TEXT NOT NULL,
  glosses TEXT NOT NULL,
  PRIMARY KEY (revision_id, cue_index)
);

CREATE TABLE media_translation (
  media_id TEXT PRIMARY KEY REFERENCES media_item(id) ON DELETE CASCADE,
  track_id TEXT NOT NULL,
  source_hash TEXT NOT NULL
);
