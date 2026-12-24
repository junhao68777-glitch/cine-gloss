CREATE TABLE local_grant (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  kind TEXT NOT NULL CHECK (kind IN ('folder','file')),
  system_uri TEXT,
  document_key TEXT,
  display_name TEXT NOT NULL,
  added_utc INTEGER NOT NULL
);
CREATE INDEX ix_local_grant_document ON local_grant(kind, document_key);

CREATE TABLE media_subtitle_file (
  id INTEGER PRIMARY KEY,
  media_id TEXT NOT NULL REFERENCES media_item(id) ON DELETE CASCADE,
  file_name TEXT NOT NULL COLLATE NOCASE,
  stored_name TEXT NOT NULL,
  added_utc INTEGER NOT NULL,
  UNIQUE (media_id, file_name)
);
