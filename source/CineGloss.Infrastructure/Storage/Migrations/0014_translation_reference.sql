ALTER TABLE translation_revision ADD COLUMN reference_fingerprint TEXT NOT NULL DEFAULT '';
ALTER TABLE translation_revision ADD COLUMN reference_track_label TEXT NOT NULL DEFAULT '';
ALTER TABLE media_translation ADD COLUMN reference_fingerprint TEXT NOT NULL DEFAULT '';
ALTER TABLE cue_result ADD COLUMN source TEXT NOT NULL DEFAULT '';
