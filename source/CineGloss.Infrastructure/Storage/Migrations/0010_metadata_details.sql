ALTER TABLE library_title ADD COLUMN metadata_version INTEGER NOT NULL DEFAULT 1;
ALTER TABLE library_title ADD COLUMN logo_file TEXT;
ALTER TABLE library_title ADD COLUMN tagline TEXT;
ALTER TABLE library_title ADD COLUMN tagline_en TEXT;
ALTER TABLE library_title ADD COLUMN certification TEXT;
ALTER TABLE library_title ADD COLUMN certification_region TEXT;
ALTER TABLE library_title ADD COLUMN vote_count INTEGER;
ALTER TABLE library_title ADD COLUMN countries TEXT;
ALTER TABLE library_title ADD COLUMN directors TEXT;
ALTER TABLE library_title ADD COLUMN writers TEXT;
ALTER TABLE library_title ADD COLUMN composers TEXT;
ALTER TABLE library_title ADD COLUMN creators TEXT;
ALTER TABLE library_title ADD COLUMN cast_members TEXT;

ALTER TABLE library_episode_name ADD COLUMN overview TEXT;
ALTER TABLE library_episode_name ADD COLUMN runtime_minutes INTEGER;
