ALTER TABLE media_item ADD COLUMN kind TEXT;
ALTER TABLE media_item ADD COLUMN identified_title TEXT;
ALTER TABLE media_item ADD COLUMN year INTEGER;
ALTER TABLE media_item ADD COLUMN season INTEGER;
ALTER TABLE media_item ADD COLUMN episode INTEGER;
ALTER TABLE media_item ADD COLUMN series_key TEXT;
ALTER TABLE media_item ADD COLUMN identify_version INTEGER;

CREATE TABLE series_context (
  series_key TEXT NOT NULL,
  revision INTEGER NOT NULL,
  status TEXT NOT NULL CHECK (status IN ('ready','failed')),
  background TEXT NOT NULL,
  glossary TEXT NOT NULL,
  sources TEXT NOT NULL,
  created_utc INTEGER NOT NULL,
  PRIMARY KEY (series_key, revision)
);
