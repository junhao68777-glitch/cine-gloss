CREATE TABLE media_translation_new (
  media_id TEXT NOT NULL REFERENCES media_item(id) ON DELETE CASCADE,
  track_id TEXT NOT NULL,
  source_hash TEXT NOT NULL,
  track_label TEXT NOT NULL DEFAULT '',
  linked_utc INTEGER NOT NULL DEFAULT 0,
  PRIMARY KEY (media_id, track_id)
);

INSERT INTO media_translation_new(media_id, track_id, source_hash, track_label, linked_utc)
SELECT mt.media_id, mt.track_id, mt.source_hash, '', COALESCE((
  SELECT MAX(tr.created_utc) FROM translation_revision tr WHERE tr.source_hash = mt.source_hash
), 0)
FROM media_translation mt;

DROP TABLE media_translation;
ALTER TABLE media_translation_new RENAME TO media_translation;
CREATE INDEX ix_media_translation_source ON media_translation(source_hash);
