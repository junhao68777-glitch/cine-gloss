CREATE TABLE library_root (
  id INTEGER PRIMARY KEY,
  path TEXT NOT NULL UNIQUE COLLATE NOCASE,
  added_utc INTEGER NOT NULL,
  last_scan_utc INTEGER
);

CREATE TABLE library_title (
  id INTEGER PRIMARY KEY,
  group_key TEXT NOT NULL UNIQUE,
  kind TEXT NOT NULL CHECK (kind IN ('movie','tv')),
  title TEXT NOT NULL,
  year INTEGER
);

ALTER TABLE media_item ADD COLUMN root_id INTEGER REFERENCES library_root(id) ON DELETE SET NULL;
ALTER TABLE media_item ADD COLUMN title_id INTEGER REFERENCES library_title(id) ON DELETE SET NULL;
ALTER TABLE media_item ADD COLUMN is_missing INTEGER NOT NULL DEFAULT 0;

CREATE INDEX ix_media_item_root ON media_item(root_id);
CREATE INDEX ix_media_item_title ON media_item(title_id);
