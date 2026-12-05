CREATE TABLE media_reference_choice (
  media_id TEXT PRIMARY KEY REFERENCES media_item(id) ON DELETE CASCADE,
  mode TEXT NOT NULL CHECK (mode IN ('track','none')),
  track_id TEXT NOT NULL DEFAULT ''
);
