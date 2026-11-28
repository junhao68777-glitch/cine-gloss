CREATE TABLE subtitle_track_cache (
  media_id TEXT NOT NULL REFERENCES media_item(id) ON DELETE CASCADE,
  track_id TEXT NOT NULL,
  extractor_version TEXT NOT NULL,
  source_size INTEGER NOT NULL,
  source_last_write_utc INTEGER NOT NULL,
  source_hash TEXT NOT NULL,
  cue_count INTEGER NOT NULL,
  cues BLOB NOT NULL,
  PRIMARY KEY (media_id, track_id)
);
