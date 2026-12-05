using CineGloss.Core.Subtitles;

namespace CineGloss.Core.Translation.Reference;

public enum ReferenceKind { Simplified, Traditional, Bilingual }

public sealed record ReferenceCandidate(SubtitleTrack Track, ReferenceKind Kind, int? CueCount);
