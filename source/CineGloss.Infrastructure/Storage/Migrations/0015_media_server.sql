CREATE TABLE media_server (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  kind TEXT NOT NULL CHECK (kind IN ('jellyfin','emby')),
  server_id TEXT NOT NULL UNIQUE,
  name TEXT NOT NULL,
  address TEXT NOT NULL,
  user_id TEXT NOT NULL,
  user_name TEXT NOT NULL,
  added_utc INTEGER NOT NULL,
  last_sync_utc INTEGER,
  state TEXT NOT NULL DEFAULT 'online' CHECK (state IN ('online','offline','expired')),
  state_utc INTEGER
);

CREATE TABLE media_server_library (
  server_row_id INTEGER NOT NULL REFERENCES media_server(id) ON DELETE CASCADE,
  library_id TEXT NOT NULL,
  name TEXT NOT NULL,
  kind TEXT NOT NULL CHECK (kind IN ('movie','tv')),
  item_count INTEGER NOT NULL DEFAULT 0,
  is_selected INTEGER NOT NULL DEFAULT 1,
  PRIMARY KEY (server_row_id, library_id)
);

ALTER TABLE media_item ADD COLUMN server_id INTEGER REFERENCES media_server(id) ON DELETE SET NULL;
ALTER TABLE media_item ADD COLUMN server_item_id TEXT;
ALTER TABLE media_item ADD COLUMN media_source_id TEXT;
ALTER TABLE media_item ADD COLUMN container TEXT;
ALTER TABLE media_item ADD COLUMN server_library_id TEXT;
CREATE INDEX ix_media_item_server ON media_item(server_id);
ALTER TABLE library_title ADD COLUMN source TEXT NOT NULL DEFAULT 'local' CHECK (source IN ('local','server'));
ALTER TABLE library_title ADD COLUMN preferred_source TEXT;
ALTER TABLE library_title ADD COLUMN image_signature TEXT;
ALTER TABLE watch_history ADD COLUMN from_other_device INTEGER NOT NULL DEFAULT 0;
ALTER TABLE watch_history ADD COLUMN pushed_utc INTEGER;

CREATE TABLE server_pending_progress (
  media_id TEXT PRIMARY KEY REFERENCES media_item(id) ON DELETE CASCADE,
  position_ms INTEGER NOT NULL,
  is_completed INTEGER NOT NULL,
  recorded_utc INTEGER NOT NULL
);
