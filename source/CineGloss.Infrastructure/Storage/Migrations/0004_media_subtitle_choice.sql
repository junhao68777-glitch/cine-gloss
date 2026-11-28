CREATE TABLE media_subtitle_choice (
  media_id TEXT PRIMARY KEY REFERENCES media_item(id) ON DELETE CASCADE,
  track_id TEXT NOT NULL,
  use_original_ass_style INTEGER NOT NULL DEFAULT 0
);
