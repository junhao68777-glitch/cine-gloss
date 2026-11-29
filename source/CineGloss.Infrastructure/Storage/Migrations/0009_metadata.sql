ALTER TABLE library_title ADD COLUMN metadata_state TEXT NOT NULL DEFAULT 'pending'
  CHECK (metadata_state IN ('pending','matched','unmatched','failed'));
ALTER TABLE library_title ADD COLUMN metadata_utc INTEGER;
ALTER TABLE library_title ADD COLUMN tmdb_id INTEGER;
ALTER TABLE library_title ADD COLUMN is_manual INTEGER NOT NULL DEFAULT 0;
ALTER TABLE library_title ADD COLUMN display_title TEXT;
ALTER TABLE library_title ADD COLUMN original_title TEXT;
ALTER TABLE library_title ADD COLUMN overview TEXT;
ALTER TABLE library_title ADD COLUMN rating REAL;
ALTER TABLE library_title ADD COLUMN genres TEXT;
ALTER TABLE library_title ADD COLUMN release_date TEXT;
ALTER TABLE library_title ADD COLUMN runtime_minutes INTEGER;
ALTER TABLE library_title ADD COLUMN season_count INTEGER;
ALTER TABLE library_title ADD COLUMN poster_file TEXT;
ALTER TABLE library_title ADD COLUMN backdrop_file TEXT;
ALTER TABLE library_title ADD COLUMN characters TEXT;

CREATE TABLE library_episode_name (
  title_id INTEGER NOT NULL REFERENCES library_title(id) ON DELETE CASCADE,
  season INTEGER NOT NULL,
  episode INTEGER NOT NULL,
  name TEXT NOT NULL,
  PRIMARY KEY (title_id, season, episode)
);
