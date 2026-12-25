CREATE TABLE server_history_deletion (
  media_id TEXT PRIMARY KEY REFERENCES media_item(id) ON DELETE CASCADE,
  deleted_utc INTEGER NOT NULL
);
