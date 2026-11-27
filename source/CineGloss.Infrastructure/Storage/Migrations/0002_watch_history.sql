CREATE TABLE watch_history (
  media_id TEXT PRIMARY KEY REFERENCES media_item(id) ON DELETE CASCADE,
  last_watched_utc INTEGER NOT NULL,
  position_ms INTEGER NOT NULL,
  duration_ms INTEGER,
  is_completed INTEGER NOT NULL
);
CREATE INDEX ix_watch_history_last_watched ON watch_history(last_watched_utc DESC);
