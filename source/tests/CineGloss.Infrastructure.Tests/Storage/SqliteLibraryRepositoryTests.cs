using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.Playback;
using CineGloss.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Storage;

public sealed class SqliteLibraryRepositoryTests : IDisposable
{
    private static readonly DateTimeOffset BaseTime = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);
    private readonly string directory = TestPaths.NewTempDirectory();
    private readonly SqliteDatabase database;
    private readonly SqliteLibraryRepository repository;
    private readonly SqliteMediaItemRepository mediaItems;
    private readonly SqliteWatchHistoryRepository watchHistory;

    public SqliteLibraryRepositoryTests()
    {
        database = new SqliteDatabase(Path.Combine(directory, "library.db"));
        repository = new SqliteLibraryRepository(database);
        mediaItems = new SqliteMediaItemRepository(database);
        watchHistory = new SqliteWatchHistoryRepository(database);
    }

    [Fact]
    public void Apply_scan_groups_movies_and_seasons()
    {
        var root = repository.AddRoot(@"D:\Media", BaseTime);
        var changes = new ScanChanges([
            Scanned(@"D:\Media\Movies\Alpha.Movie.2019.mkv", 100, BaseTime),
            Scanned(@"D:\Media\Movies\Beta.Film.2021.mp4", 200, BaseTime),
            Scanned(@"D:\Media\Movies\Gamma.mkv", 300, BaseTime),
            Scanned(@"D:\Media\Shows\Sample.Show\Season 1\Sample.Show.S01E01.mkv", 400, BaseTime),
            Scanned(@"D:\Media\Shows\Sample.Show\Season 1\Sample.Show.S01E02.mkv", 500, BaseTime),
            Scanned(@"D:\Media\Shows\Sample.Show\Season 2\Sample.Show.S02E01.mkv", 600, BaseTime)
        ], []);

        var applied = repository.ApplyScan(root.Id, changes, _ => true, BaseTime.AddMinutes(1));
        Assert.Equal(new ScanApplyResult(6, 0, 0, 0), applied);

        var movies = repository.ListTitles(MediaKind.Movie);
        Assert.Equal(3, movies.Count);

        var shows = repository.ListTitles(MediaKind.Tv);
        var show = Assert.Single(shows);
        Assert.Equal("Sample Show", show.Title);
        Assert.Equal([1, 2], show.Seasons);
        Assert.Equal(3, show.FileCount);

        var detail = repository.GetTitle(show.Id);
        Assert.NotNull(detail);
        Assert.Equal([(1, 1), (1, 2), (2, 1)], detail.Files.Select(f => (f.Season!.Value, f.Episode!.Value)).ToArray());
    }

    [Fact]
    public void Rescan_updates_identification_without_new_media_id()
    {
        var root = repository.AddRoot(@"D:\Media", BaseTime);
        var path = @"D:\Media\Movies\Alpha.Movie.2019.mkv";
        repository.ApplyScan(root.Id, new ScanChanges([Scanned(path, 100, BaseTime)], []), _ => true, BaseTime);
        var originalId = Assert.Single(repository.ListFiles(root.Id)).MediaId;

        var applied = repository.ApplyScan(root.Id, new ScanChanges([Scanned(path, 250, BaseTime.AddMinutes(5))], []), _ => true, BaseTime.AddMinutes(6));

        Assert.Equal(new ScanApplyResult(0, 1, 0, 0), applied);
        var updated = Assert.Single(repository.ListFiles(root.Id));
        Assert.Equal(originalId, updated.MediaId);
        Assert.Equal(250, updated.Size);
    }

    [Fact]
    public void Relinks_moved_file_keeping_media_id_and_history()
    {
        var oldRoot = repository.AddRoot(@"D:\OldMedia", BaseTime);
        var oldPath = @"D:\OldMedia\Movies\Alpha.Movie.2019.mkv";
        repository.ApplyScan(oldRoot.Id, new ScanChanges([Scanned(oldPath, 1024, BaseTime)], []), _ => true, BaseTime);
        var originalId = Assert.Single(repository.ListFiles(oldRoot.Id)).MediaId;
        var record = new WatchRecord(originalId, BaseTime.AddMinutes(10), TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(90), false);
        watchHistory.Save(record);

        var newRoot = repository.AddRoot(@"E:\NewMedia", BaseTime.AddHours(1));
        var newPath = @"E:\NewMedia\Films\Alpha.Movie.2019.mkv";
        var relinked = repository.ApplyScan(newRoot.Id, new ScanChanges([Scanned(newPath, 1024, BaseTime)], []),
            p => !string.Equals(p, oldPath, StringComparison.OrdinalIgnoreCase), BaseTime.AddHours(1));

        Assert.Equal(new ScanApplyResult(0, 0, 1, 0), relinked);
        var moved = Assert.Single(repository.ListFiles(newRoot.Id));
        Assert.Equal(originalId, moved.MediaId);
        Assert.Equal(newPath, moved.Path);
        Assert.Equal(record, watchHistory.Find(originalId));

        var duplicatePath = @"E:\NewMedia\Copy\Alpha.Movie.2019.mkv";
        var added = repository.ApplyScan(newRoot.Id, new ScanChanges([Scanned(duplicatePath, 1024, BaseTime)], []),
            _ => true, BaseTime.AddHours(2));
        Assert.Equal(new ScanApplyResult(1, 0, 0, 0), added);
        Assert.Equal(2, repository.ListFiles(newRoot.Id).Count);
    }

    [Fact]
    public void Missing_files_leave_walls_but_keep_history()
    {
        var root = repository.AddRoot(@"D:\Media", BaseTime);
        ScannedFile[] episodes =
        [
            Scanned(@"D:\Media\Shows\Sample.Show.S01E01.mkv", 100, BaseTime),
            Scanned(@"D:\Media\Shows\Sample.Show.S01E02.mkv", 200, BaseTime),
            Scanned(@"D:\Media\Shows\Sample.Show.S02E01.mkv", 300, BaseTime)
        ];
        repository.ApplyScan(root.Id, new ScanChanges(episodes, []), _ => true, BaseTime);
        var ids = repository.ListFiles(root.Id).Select(f => f.MediaId).ToArray();
        var record = new WatchRecord(ids[0], BaseTime.AddMinutes(5), TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(45), false);
        watchHistory.Save(record);

        var missing = repository.ApplyScan(root.Id, new ScanChanges([], ids), _ => false, BaseTime.AddMinutes(10));
        Assert.Equal(new ScanApplyResult(0, 0, 0, 3), missing);
        Assert.Empty(repository.ListTitles(MediaKind.Tv));
        Assert.Equal(record, watchHistory.Find(ids[0]));

        repository.ApplyScan(root.Id, new ScanChanges(episodes, []), _ => true, BaseTime.AddMinutes(20));
        Assert.Single(repository.ListTitles(MediaKind.Tv));
    }

    [Fact]
    public void Remove_root_hides_titles_and_keeps_history()
    {
        var root = repository.AddRoot(@"D:\Media", BaseTime);
        repository.ApplyScan(root.Id, new ScanChanges([Scanned(@"D:\Media\Alpha.Movie.2019.mkv", 100, BaseTime)], []), _ => true, BaseTime);
        var mediaId = Assert.Single(repository.ListFiles(root.Id)).MediaId;
        var record = new WatchRecord(mediaId, BaseTime.AddMinutes(5), TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(90), false);
        watchHistory.Save(record);

        repository.RemoveRoot(root.Id);

        Assert.Empty(repository.ListRoots());
        Assert.Empty(repository.ListTitles(MediaKind.Movie));
        Assert.NotNull(mediaItems.Find(mediaId));
        Assert.Equal(record, watchHistory.Find(mediaId));
    }

    [Fact]
    public void Failed_identification_becomes_movie_titled_by_file_name()
    {
        var root = repository.AddRoot(@"D:\Media", BaseTime);
        var file = new MediaFileInfo(@"D:\Media\Season 2\Show.S01E03.mkv", 100, BaseTime);
        var scanned = new ScannedFile(file, null, FileNameIdentifier.Version);

        repository.ApplyScan(root.Id, new ScanChanges([scanned], []), _ => true, BaseTime);

        var movie = Assert.Single(repository.ListTitles(MediaKind.Movie));
        Assert.Equal("Show.S01E03", movie.Title);
        Assert.Null(movie.Year);
    }

    [Fact]
    public void Single_opened_file_is_not_listed_until_scanned()
    {
        var path = Path.GetFullPath(@"D:\Media\Single.Movie.2022.mkv");
        var item = mediaItems.GetOrAdd(new VideoIdentity(path, 500, BaseTime));

        Assert.Empty(repository.ListTitles(MediaKind.Movie));

        var root = repository.AddRoot(@"D:\Media", BaseTime);
        repository.ApplyScan(root.Id, new ScanChanges([Scanned(path, 500, BaseTime)], []), _ => true, BaseTime.AddMinutes(1));

        var movie = Assert.Single(repository.ListTitles(MediaKind.Movie));
        var detail = repository.GetTitle(movie.Id);
        Assert.NotNull(detail);
        Assert.Equal(item.Id, Assert.Single(detail.Files).MediaId);
    }

    [Fact]
    public void Root_item_count_and_last_scan_are_reported()
    {
        var root = repository.AddRoot(@"D:\Media", BaseTime);
        var scannedUtc = BaseTime.AddMinutes(15);
        repository.ApplyScan(root.Id, new ScanChanges([
            Scanned(@"D:\Media\One.2020.mkv", 100, BaseTime),
            Scanned(@"D:\Media\Two.2021.mkv", 200, BaseTime)
        ], []), _ => true, scannedUtc);

        var listed = Assert.Single(repository.ListRoots());
        Assert.Equal(2, listed.ItemCount);
        Assert.Equal(scannedUtc, listed.LastScanUtc);

        var firstId = repository.ListFiles(root.Id)[0].MediaId;
        repository.ApplyScan(root.Id, new ScanChanges([], [firstId]), _ => true, scannedUtc.AddMinutes(1));
        listed = Assert.Single(repository.ListRoots());
        Assert.Equal(1, listed.ItemCount);
    }

    [Fact]
    public void Title_summary_uses_latest_frame()
    {
        var root = repository.AddRoot(@"D:\Media", BaseTime);
        repository.ApplyScan(root.Id, new ScanChanges([
            Scanned(@"D:\Media\Shows\Sample.Show.S01E01.mkv", 100, BaseTime)
        ], []), _ => true, BaseTime);
        repository.ApplyScan(root.Id, new ScanChanges([
            Scanned(@"D:\Media\Shows\Sample.Show.S01E02.mkv", 200, BaseTime)
        ], []), _ => true, BaseTime.AddMinutes(10));

        var files = repository.ListFiles(root.Id);
        var e1 = files.Single(f => f.Path.EndsWith("S01E01.mkv", StringComparison.OrdinalIgnoreCase));
        var e2 = files.Single(f => f.Path.EndsWith("S01E02.mkv", StringComparison.OrdinalIgnoreCase));
        var tech = new MediaTechInfo(1920, 1080, VideoDynamicRange.Sdr, "aac", 2, 1, TimeSpan.FromMinutes(45));
        repository.SaveProbe(e1.MediaId, tech, $"{e1.MediaId}.jpg", 1);
        repository.SaveProbe(e2.MediaId, tech, $"{e2.MediaId}.jpg", 1);

        var show = Assert.Single(repository.ListTitles(MediaKind.Tv));
        Assert.Equal($"{e2.MediaId}.jpg", show.FrameFile);
        var detail = repository.GetTitle(show.Id);
        Assert.NotNull(detail);
        Assert.Equal($"{e2.MediaId}.jpg", detail.Summary.FrameFile);
        Assert.Equal(tech, detail.Files[0].Tech);
    }

    [Fact]
    public void Saved_metadata_appears_in_summary_and_detail()
    {
        var root = repository.AddRoot(@"D:\TV", BaseTime);
        repository.ApplyScan(root.Id, new ScanChanges([
            Scanned(@"D:\TV\Sample.Show.S01E02.mkv", 100, BaseTime)
        ], []), _ => true, BaseTime);
        var titleId = Assert.Single(repository.ListTitles(MediaKind.Tv)).Id;

        var meta = new MediaMetadata(MediaKind.Tv, 202, "示例剧集", "Sample Show", "测试简介", 8.6,
            ["剧情", "奇幻"], "2015-04-12", null, 5, "/p.jpg", "/b.jpg", ["Jon Sample"])
        {
            Tagline = "凛冬将至",
            TaglineEn = "Winter is coming",
            Certification = "TV-MA",
            CertificationRegion = "US",
            VoteCount = 25000,
            Countries = ["US", "GB"],
            Creators = ["主创甲"],
            Composers = ["作曲乙"],
            Cast = [new CastMember(21, "演员丙", "Jon Snow", "/p21.jpg") { ProfileFile = "tmdb-person-21.jpg" }]
        };
        repository.SaveMetadata(titleId, meta, [new EpisodeName(1, 2, "黑与白之屋") { Overview = "第二集简介", RuntimeMinutes = 56 }],
            new MetadataImages("tmdb-tv-202-poster.jpg", "tmdb-tv-202-backdrop.jpg", "tmdb-tv-202-logo.png"), false, BaseTime.AddMinutes(5));

        var summary = Assert.Single(repository.ListTitles(MediaKind.Tv));
        Assert.Equal("示例剧集", summary.Title);
        Assert.True(summary.IsMatched);
        Assert.Equal(8.6, summary.Rating);
        Assert.Equal("tmdb-tv-202-poster.jpg", summary.PosterFile);

        var detail = repository.GetTitle(titleId);
        Assert.NotNull(detail);
        Assert.Equal("测试简介", detail.Overview);
        Assert.Equal(["剧情", "奇幻"], detail.Genres);
        Assert.Equal(202, detail.TmdbId);
        var file = Assert.Single(detail.Files);
        Assert.Equal("黑与白之屋", file.EpisodeName);
        Assert.Equal("第二集简介", file.EpisodeOverview);
        Assert.Equal(56, file.EpisodeRuntimeMinutes);
        Assert.Equal("tmdb-tv-202-backdrop.jpg", detail.BackdropFile);
        Assert.Equal("tmdb-tv-202-logo.png", detail.LogoFile);
        Assert.Equal("凛冬将至", detail.Tagline);
        Assert.Equal("Winter is coming", detail.TaglineEn);
        Assert.Equal("TV-MA", detail.Certification);
        Assert.Equal("US", detail.CertificationRegion);
        Assert.Equal(25000, detail.VoteCount);
        Assert.Equal(["US", "GB"], detail.Countries);
        Assert.Equal(["主创甲"], detail.Creators);
        Assert.Equal(["作曲乙"], detail.Composers);
        Assert.Empty(detail.Directors);
        Assert.Equal(meta.Cast, detail.Cast);
        Assert.Empty(repository.ListMetadataPending(includeFailed: true));
    }

    [Fact]
    public void Search_matches_title_original_title_and_file_name()
    {
        var root = repository.AddRoot(@"D:\Media", BaseTime);
        repository.ApplyScan(root.Id, new ScanChanges([
            Scanned(@"D:\Media\Movies\Alpha.Movie.2019.1080p.WEB-DL.mkv", 100, BaseTime),
            Scanned(@"D:\Media\Shows\Sample.Show.S01E01.mkv", 200, BaseTime.AddMinutes(1))
        ], []), _ => true, BaseTime);
        var tvId = Assert.Single(repository.ListTitles(MediaKind.Tv)).Id;
        repository.SaveMetadata(tvId, new MediaMetadata(MediaKind.Tv, 202, "权力的游戏", "Game of Thrones", null, 9.0,
            [], "2011-04-17", null, 8, null, null, []), [], new MetadataImages(null, null, null), false, BaseTime);

        Assert.Single(repository.Search("权力的游戏", 20));
        Assert.Single(repository.Search("Thrones", 20));
        Assert.Single(repository.Search("1080p", 20));
        Assert.Single(repository.Search("alpha", 20));
    }

    [Fact]
    public void Search_ranks_prefix_matches_first()
    {
        var root = repository.AddRoot(@"D:\Media", BaseTime);
        repository.ApplyScan(root.Id, new ScanChanges([
            Scanned(@"D:\Media\The.Star.Wars.2019.mkv", 100, BaseTime)
        ], []), _ => true, BaseTime.AddMinutes(10));
        repository.ApplyScan(root.Id, new ScanChanges([
            Scanned(@"D:\Media\Star.Trek.2020.mkv", 200, BaseTime)
        ], []), _ => true, BaseTime);

        var results = repository.Search("Star", 20);
        Assert.Equal(2, results.Count);
        Assert.Equal("Star Trek", results[0].Title);
        Assert.Equal("The Star Wars", results[1].Title);
    }

    [Fact]
    public void Search_excludes_items_outside_walls()
    {
        var root = repository.AddRoot(@"D:\Media", BaseTime);
        repository.ApplyScan(root.Id, new ScanChanges([
            Scanned(@"D:\Media\Visible.2020.mkv", 100, BaseTime),
            Scanned(@"D:\Media\Gone.2020.mkv", 200, BaseTime)
        ], []), _ => true, BaseTime);
        var goneId = repository.ListFiles(root.Id).Single(f => f.Path.Contains("Gone")).MediaId;
        repository.ApplyScan(root.Id, new ScanChanges([], [goneId]), _ => false, BaseTime.AddMinutes(1));
        _ = mediaItems.GetOrAdd(new VideoIdentity(Path.GetFullPath(@"D:\Loose\SingleFile.mkv"), 100, BaseTime));

        Assert.Empty(repository.Search("Gone", 20));
        Assert.Empty(repository.Search("SingleFile", 20));
        Assert.Single(repository.Search("Visible", 20));
    }

    [Fact]
    public void Search_escapes_like_wildcards()
    {
        var root = repository.AddRoot(@"D:\Media", BaseTime);
        repository.ApplyScan(root.Id, new ScanChanges([
            Scanned(@"D:\Media\Normal.Movie.2020.mkv", 100, BaseTime),
            Scanned(@"D:\Media\100%.Special.2020.mkv", 200, BaseTime)
        ], []), _ => true, BaseTime);

        var percentHits = repository.Search("%", 20);
        Assert.Single(percentHits);
        Assert.Contains("%", percentHits[0].Title);
        Assert.Empty(repository.Search("_", 20));
    }

    [Fact]
    public void Search_limits_results()
    {
        var root = repository.AddRoot(@"D:\Media", BaseTime);
        var files = Enumerable.Range(1, 25)
            .Select(i => Scanned($@"D:\Media\Item.{i}.2020.mkv", i * 100, BaseTime))
            .ToArray();
        repository.ApplyScan(root.Id, new ScanChanges(files, []), _ => true, BaseTime);

        Assert.Equal(20, repository.Search("Item", 20).Count);
    }

    [Fact]
    public void Scan_adopts_a_single_file_record_by_document_key()
    {
        var grants = new SqliteLocalGrantStore(database);
        const string docKey = "com.android.externalstorage.documents|primary:Movies/Alpha.2020.mkv";
        var singleGrant = grants.Add(LocalGrantKind.File, "content://single/1", docKey, "Alpha.2020.mkv", BaseTime);
        var singlePath = LocalFilePath.ForFile(singleGrant.Id, "Alpha.2020.mkv");
        var original = mediaItems.GetOrAdd(new VideoIdentity(singlePath, 1024, BaseTime));

        var folderGrant = grants.Add(LocalGrantKind.Folder, "content://tree/movies",
            "com.android.externalstorage.documents|primary:Movies", "Movies", BaseTime);
        var folderRoot = repository.AddRoot(LocalFilePath.ForFolder(folderGrant.Id, "Movies"), BaseTime);
        var folderFilePath = LocalFilePath.Combine(folderRoot.Path, "Alpha.2020.mkv");

        var applied = repository.ApplyScan(folderRoot.Id, new ScanChanges([
            new ScannedFile(
                new MediaFileInfo(folderFilePath, 1024, BaseTime) { DocumentKey = docKey },
                FileNameIdentifier.Identify(folderFilePath),
                FileNameIdentifier.Version)
        ], []), _ => true, BaseTime.AddMinutes(1));

        Assert.Equal(1, applied.Relinked);
        var file = Assert.Single(repository.ListFiles(folderRoot.Id));
        Assert.Equal(original.Id, file.MediaId);
        Assert.Equal(folderFilePath, file.Path);
    }

    [Fact]
    public void Scan_adopts_a_single_file_record_from_another_provider()
    {
        var grants = new SqliteLocalGrantStore(database);
        var singleGrant = grants.Add(LocalGrantKind.File, "content://media/video/99",
            "com.android.providers.media.documents|video:99", "Beta.2021.mkv", BaseTime);
        var singlePath = LocalFilePath.ForFile(singleGrant.Id, "Beta.2021.mkv");
        var original = mediaItems.GetOrAdd(new VideoIdentity(singlePath, 2048, BaseTime));

        var folderGrant = grants.Add(LocalGrantKind.Folder, "content://tree/movies",
            "com.android.externalstorage.documents|primary:Movies", "Movies", BaseTime);
        var folderRoot = repository.AddRoot(LocalFilePath.ForFolder(folderGrant.Id, "Movies"), BaseTime);
        var folderFilePath = LocalFilePath.Combine(folderRoot.Path, "Beta.2021.mkv");

        var applied = repository.ApplyScan(folderRoot.Id, new ScanChanges([
            new ScannedFile(
                new MediaFileInfo(folderFilePath, 2048, BaseTime.AddMilliseconds(789))
                {
                    DocumentKey = "com.android.externalstorage.documents|primary:Movies/Beta.2021.mkv"
                },
                FileNameIdentifier.Identify(folderFilePath),
                FileNameIdentifier.Version)
        ], []), _ => true, BaseTime.AddMinutes(1));

        Assert.Equal(1, applied.Relinked);
        var file = Assert.Single(repository.ListFiles(folderRoot.Id));
        Assert.Equal(original.Id, file.MediaId);
        Assert.Single(repository.ListTitles(MediaKind.Movie));
    }

    [Fact]
    public void Copy_still_present_in_another_folder_is_not_adopted()
    {
        var grants = new SqliteLocalGrantStore(database);
        var g1 = grants.Add(LocalGrantKind.Folder, "content://tree/1", "auth|primary:A", "A", BaseTime);
        var g2 = grants.Add(LocalGrantKind.Folder, "content://tree/2", "auth|primary:B", "B", BaseTime);
        var root1 = repository.AddRoot(LocalFilePath.ForFolder(g1.Id, "A"), BaseTime);
        var root2 = repository.AddRoot(LocalFilePath.ForFolder(g2.Id, "B"), BaseTime);
        var path1 = LocalFilePath.Combine(root1.Path, "Gamma.2022.mkv");
        var path2 = LocalFilePath.Combine(root2.Path, "Gamma.2022.mkv");

        repository.ApplyScan(root1.Id, new ScanChanges([
            new ScannedFile(new MediaFileInfo(path1, 4096, BaseTime), FileNameIdentifier.Identify(path1), FileNameIdentifier.Version)
        ], []), _ => true, BaseTime);

        var applied = repository.ApplyScan(root2.Id, new ScanChanges([
            new ScannedFile(new MediaFileInfo(path2, 4096, BaseTime), FileNameIdentifier.Identify(path2), FileNameIdentifier.Version)
        ], []), path => string.Equals(path, path1, StringComparison.OrdinalIgnoreCase), BaseTime.AddMinutes(1));

        Assert.Equal(1, applied.Added);
        Assert.Equal(0, applied.Relinked);
        var f1 = Assert.Single(repository.ListFiles(root1.Id));
        var f2 = Assert.Single(repository.ListFiles(root2.Id));
        Assert.NotEqual(f1.MediaId, f2.MediaId);
    }

    private static ScannedFile Scanned(string path, long size, DateTimeOffset lastWrite) =>
        new(new MediaFileInfo(path, size, lastWrite), FileNameIdentifier.Identify(path), FileNameIdentifier.Version);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(directory, recursive: true);
    }
}
