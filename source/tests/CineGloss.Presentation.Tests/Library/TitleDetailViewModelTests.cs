using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Playback;
using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Library;
using CineGloss.Presentation.Tests.Fakes;

namespace CineGloss.Presentation.Tests.Library;

public sealed class TitleDetailViewModelTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);
    private static readonly VideoTranslationStatus Untranslated = new(VideoTranslationState.NotTranslated, 0, 0, false);

    [Fact]
    public void Unwatched_show_plays_first_episode()
    {
        var repo = new FakeLibraryRepository();
        repo.AddTitle(MakeShow());
        var vm = new TitleDetailViewModel(1, repo, new MemoryHistory(), new LibraryImages(@"E:\p", @"E:\f", _ => true), _ => Untranslated);

        vm.Reload();

        Assert.True(vm.Exists);
        Assert.Equal("播放 第 1 季 第 1 集", vm.PrimaryLabel);
        Assert.Equal(new PlayAction("e1", @"D:\TV\S01E01.mkv", true), vm.Primary);
        Assert.Null(vm.FromStart);
    }

    [Fact]
    public void Partly_watched_episode_continues()
    {
        var repo = new FakeLibraryRepository();
        repo.AddTitle(MakeShow());
        var history = new MemoryHistory();
        history.Save(new WatchRecord("e2", T0.AddMinutes(5), new TimeSpan(0, 12, 34), TimeSpan.FromMinutes(45), false));
        var vm = new TitleDetailViewModel(1, repo, history, new LibraryImages(@"E:\p", @"E:\f", _ => true), _ => Untranslated);

        vm.Reload();

        Assert.Equal("继续播放 第 1 季 第 2 集 · 剩 33 分钟", vm.PrimaryLabel);
        Assert.Equal(new PlayAction("e2", @"D:\TV\S01E02.mkv", false), vm.Primary);
        Assert.Equal(new PlayAction("e2", @"D:\TV\S01E02.mkv", true), vm.FromStart);
    }

    [Fact]
    public void Completed_target_plays_from_start()
    {
        var repo = new FakeLibraryRepository();
        repo.AddTitle(MakeShow());
        var history = new MemoryHistory();
        history.Save(new WatchRecord("e2", T0.AddMinutes(5), TimeSpan.FromMinutes(44), TimeSpan.FromMinutes(45), true));
        var vm = new TitleDetailViewModel(1, repo, history, new LibraryImages(@"E:\p", @"E:\f", _ => true), _ => Untranslated);

        vm.Reload();

        Assert.Equal("播放 第 1 季 第 2 集", vm.PrimaryLabel);
        Assert.Equal(new PlayAction("e2", @"D:\TV\S01E02.mkv", true), vm.Primary);
        Assert.Null(vm.FromStart);
    }

    [Fact]
    public void Movie_labels_omit_episode()
    {
        var repo = new FakeLibraryRepository();
        var summary = new LibraryTitleSummary(2, MediaKind.Movie, "Alpha", 2019, T0, 1, []);
        repo.AddTitle(new LibraryTitleDetail(summary, [new LibraryFileEntry("m1", @"D:\Movies\Alpha.mkv", null, null, T0)]));
        var history = new MemoryHistory();
        history.Save(new WatchRecord("m1", T0.AddMinutes(5), TimeSpan.FromMinutes(45), TimeSpan.FromMinutes(130), false));
        var vm = new TitleDetailViewModel(2, repo, history, new LibraryImages(@"E:\p", @"E:\f", _ => true), _ => Untranslated);

        vm.Reload();

        Assert.Equal("继续播放 · 剩 85 分钟", vm.PrimaryLabel);
        Assert.Equal(new PlayAction("m1", @"D:\Movies\Alpha.mkv", true), vm.FromStart);
    }

    [Fact]
    public void Meta_lists_year_kind_genres_rating_and_translation_label()
    {
        var repo = new FakeLibraryRepository();
        var summary = new LibraryTitleSummary(2, MediaKind.Movie, "Alpha", 2019, T0, 1, [])
        {
            Rating = 8.4,
            IsMatched = true
        };
        repo.AddTitle(new LibraryTitleDetail(summary, [new LibraryFileEntry("m1", @"D:\Movies\Alpha.mkv", null, null, T0)])
        {
            Genres = ["剧情", "科幻"],
            RuntimeMinutes = 130
        });
        var vm = new TitleDetailViewModel(2, repo, new MemoryHistory(), new LibraryImages(@"E:\p", @"E:\f", _ => true),
            _ => new VideoTranslationStatus(VideoTranslationState.Translated, 100, 100, false));

        vm.Reload();

        Assert.Equal(["2019", "电影 · 2 小时 10 分", "剧情 / 科幻", "★ 8.4"], vm.Meta);
        Assert.Equal("已翻译", vm.TranslationLabel);
        Assert.Equal(StatusTone.Success, vm.TranslationTone);

        var showSummary = new LibraryTitleSummary(3, MediaKind.Tv, "Sample", 2015, T0, 2, [1, 2]) { Rating = 9.0 };
        repo.AddTitle(new LibraryTitleDetail(showSummary, [new LibraryFileEntry("s1", @"D:\TV\S01E01.mkv", 1, 1, T0)]) { SeasonCount = 5 });
        var showVm = new TitleDetailViewModel(3, repo, new MemoryHistory(), new LibraryImages(@"E:\p", @"E:\f", _ => true), _ => Untranslated);
        showVm.Reload();
        Assert.Equal(["2015", "剧集 · 5 季", "★ 9.0"], showVm.Meta);
        Assert.Equal("本季 0 / 1 集已翻译", showVm.TranslationLabel);
    }

    [Fact]
    public void Selected_season_follows_play_target()
    {
        var repo = new FakeLibraryRepository();
        var summary = new LibraryTitleSummary(1, MediaKind.Tv, "Sample Show", 2015, T0, 3, [1, 2]);
        repo.AddTitle(new LibraryTitleDetail(summary, [
            new LibraryFileEntry("e1", @"D:\TV\S01E01.mkv", 1, 1, T0),
            new LibraryFileEntry("e2", @"D:\TV\S02E01.mkv", 2, 1, T0.AddMinutes(1))
        ]));
        var history = new MemoryHistory();
        history.Save(new WatchRecord("e2", T0.AddMinutes(5), TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(45), false));
        var vm = new TitleDetailViewModel(1, repo, history, new LibraryImages(@"E:\p", @"E:\f", _ => true), _ => Untranslated);

        vm.Reload();

        Assert.Equal(2, vm.SelectedSeason);
        Assert.Single(vm.Episodes);
    }

    [Fact]
    public void Switch_season_moves_within_bounds()
    {
        var repo = new FakeLibraryRepository();
        var summary = new LibraryTitleSummary(1, MediaKind.Tv, "Sample Show", 2015, T0, 2, [1, 2]);
        repo.AddTitle(new LibraryTitleDetail(summary, [
            new LibraryFileEntry("e1", @"D:\TV\S01E01.mkv", 1, 1, T0),
            new LibraryFileEntry("e2", @"D:\TV\S02E01.mkv", 2, 1, T0.AddMinutes(1))
        ]));
        var vm = new TitleDetailViewModel(1, repo, new MemoryHistory(), new LibraryImages(@"E:\p", @"E:\f", _ => true), _ => Untranslated);
        vm.Reload();

        Assert.Equal(1, vm.SelectedSeason);
        Assert.True(vm.SwitchSeason(1));
        Assert.Equal(2, vm.SelectedSeason);
        Assert.False(vm.SwitchSeason(1));
        Assert.Equal(2, vm.SelectedSeason);
    }

    [Fact]
    public void Episode_card_text()
    {
        var repo = new FakeLibraryRepository();
        var summary = new LibraryTitleSummary(1, MediaKind.Tv, "Sample Show", 2015, T0, 3, [1]);
        var tech45 = new MediaTechInfo(1920, 1080, VideoDynamicRange.Sdr, "aac", 2, 0, TimeSpan.FromMinutes(45));
        repo.AddTitle(new LibraryTitleDetail(summary, [
            new LibraryFileEntry("e1", @"D:\TV\S01E01.mkv", 1, 1, T0) { EpisodeName = null, Tech = tech45 },
            new LibraryFileEntry("e2", @"D:\TV\S01E02.mkv", 1, 2, T0) { EpisodeName = "集名", Tech = tech45 },
            new LibraryFileEntry("e3", @"D:\TV\S01E03.mkv", 1, 3, T0) { EpisodeName = "第三集", Tech = null }
        ]));
        var history = new MemoryHistory();
        history.Save(new WatchRecord("e1", T0, TimeSpan.FromMinutes(44), TimeSpan.FromMinutes(45), true));
        history.Save(new WatchRecord("e2", T0.AddMinutes(1), new TimeSpan(0, 12, 34), TimeSpan.FromMinutes(45), false));
        var vm = new TitleDetailViewModel(1, repo, history, new LibraryImages(@"E:\p", @"E:\f", _ => true), _ => Untranslated);

        vm.Reload();

        Assert.Equal("第 1 集", vm.Episodes[0].Title);
        Assert.Equal("45 分 · 已看完 · 未翻译", vm.Episodes[0].Detail);
        Assert.Equal("2. 集名", vm.Episodes[1].Title);
        Assert.Equal("45 分 · 剩 33 分钟 · 未翻译", vm.Episodes[1].Detail);
        Assert.Equal("3. 第三集", vm.Episodes[2].Title);
        Assert.Equal("未翻译", vm.Episodes[2].Detail);
    }

    [Fact]
    public void Movie_lists_files_only_when_multiple()
    {
        var repo = new FakeLibraryRepository();
        var singleSummary = new LibraryTitleSummary(1, MediaKind.Movie, "Single", 2020, T0, 1, []);
        repo.AddTitle(new LibraryTitleDetail(singleSummary, [new LibraryFileEntry("m1", @"D:\Movies\Single.mkv", null, null, T0)]));
        var vm1 = new TitleDetailViewModel(1, repo, new MemoryHistory(), new LibraryImages(@"E:\p", @"E:\f", _ => true), _ => Untranslated);
        vm1.Reload();
        Assert.Empty(vm1.Files);

        var multiSummary = new LibraryTitleSummary(2, MediaKind.Movie, "Multi", 2020, T0, 2, []);
        repo.AddTitle(new LibraryTitleDetail(multiSummary, [
            new LibraryFileEntry("m2", @"D:\Movies\Multi.1080p.mkv", null, null, T0),
            new LibraryFileEntry("m3", @"D:\Movies\Multi.4K.mkv", null, null, T0)
        ]));
        var vm2 = new TitleDetailViewModel(2, repo, new MemoryHistory(), new LibraryImages(@"E:\p", @"E:\f", _ => true), _ => Untranslated);
        vm2.Reload();
        Assert.Equal(2, vm2.Files.Count);
        Assert.Equal("Multi.1080p.mkv", vm2.Files[0].Title);
    }

    [Fact]
    public void Backdrop_falls_back_to_poster_then_frame()
    {
        var repo = new FakeLibraryRepository();
        var summary = new LibraryTitleSummary(1, MediaKind.Movie, "Alpha", 2020, T0, 1, [])
        {
            PosterFile = "poster.jpg",
            FrameFile = "frame.jpg"
        };
        repo.AddTitle(new LibraryTitleDetail(summary, [new LibraryFileEntry("m1", @"D:\Alpha.mkv", null, null, T0)])
        {
            BackdropFile = "backdrop.jpg"
        });

        var vmWithAll = new TitleDetailViewModel(1, repo, new MemoryHistory(), new LibraryImages(@"E:\p", @"E:\f", _ => true), _ => Untranslated);
        vmWithAll.Reload();
        Assert.Equal(@"E:\p\backdrop.jpg", vmWithAll.BackdropPath);

        var vmNoBackdrop = new TitleDetailViewModel(1, repo, new MemoryHistory(),
            new LibraryImages(@"E:\p", @"E:\f", p => !p.EndsWith("backdrop.jpg")), _ => Untranslated);
        vmNoBackdrop.Reload();
        Assert.Equal(@"E:\p\poster.jpg", vmNoBackdrop.BackdropPath);

        var vmOnlyFrame = new TitleDetailViewModel(1, repo, new MemoryHistory(),
            new LibraryImages(@"E:\p", @"E:\f", p => p.EndsWith("frame.jpg")), _ => Untranslated);
        vmOnlyFrame.Reload();
        Assert.Equal(@"E:\f\frame.jpg", vmOnlyFrame.BackdropPath);
    }

    [Fact]
    public void Rematch_label_depends_on_match()
    {
        var repo = new FakeLibraryRepository();
        repo.AddTitle(new LibraryTitleDetail(new LibraryTitleSummary(1, MediaKind.Movie, "A", 2020, T0, 1, []) { IsMatched = false },
            [new LibraryFileEntry("m1", @"D:\A.mkv", null, null, T0)]));
        repo.AddTitle(new LibraryTitleDetail(new LibraryTitleSummary(2, MediaKind.Movie, "B", 2020, T0, 1, []) { IsMatched = true },
            [new LibraryFileEntry("m2", @"D:\B.mkv", null, null, T0)]));

        var vm1 = new TitleDetailViewModel(1, repo, new MemoryHistory(), new LibraryImages(@"E:\p", @"E:\f", _ => true), _ => Untranslated);
        vm1.Reload();
        Assert.Equal("手动匹配资料", vm1.RematchLabel);

        var vm2 = new TitleDetailViewModel(2, repo, new MemoryHistory(), new LibraryImages(@"E:\p", @"E:\f", _ => true), _ => Untranslated);
        vm2.Reload();
        Assert.Equal("重新匹配", vm2.RematchLabel);
    }

    [Fact]
    public void Movie_shows_logo_tagline_cast_and_facts()
    {
        var repo = new FakeLibraryRepository();
        var summary = new LibraryTitleSummary(1, MediaKind.Movie, "环太平洋", 2013, T0, 1, [])
        {
            IsMatched = true,
            Rating = 6.95,
            ReleaseDate = "2013-07-11"
        };
        repo.AddTitle(new LibraryTitleDetail(summary, [new LibraryFileEntry("m1", @"D:\Pacific.Rim.mkv", null, null, T0)])
        {
            LogoFile = "logo.png",
            TaglineEn = "To fight monsters, we created monsters.",
            Certification = "PG-13",
            CertificationRegion = "US",
            VoteCount = 14063,
            RuntimeMinutes = 131,
            Countries = ["US", "XX"],
            Directors = ["吉尔莫·德尔·托罗"],
            Writers = ["特拉维斯·比奇姆", "吉尔莫·德尔·托罗"],
            Composers = ["拉明·贾瓦迪"],
            Cast = [
                new CastMember(1, "查理·汉纳姆", "Raleigh Becket", "/a.jpg") { ProfileFile = "tmdb-person-1.jpg" },
                new CastMember(2, "菊地凛子", "Mako Mori", null)
            ]
        });
        var vm = new TitleDetailViewModel(1, repo, new MemoryHistory(),
            new LibraryImages(@"E:\p", @"E:\f", p => !p.EndsWith("missing.png")), _ => Untranslated);

        vm.Reload();

        Assert.True(vm.UsesTmdb);
        Assert.Equal(@"E:\p\logo.png", vm.LogoPath);
        Assert.Null(vm.Tagline);
        Assert.Equal("To fight monsters, we created monsters.", vm.TaglineEn);
        Assert.Equal("PG-13", vm.Certification);
        Assert.Equal([
            new CastItem("查理·汉纳姆", "Raleigh Becket", @"E:\p\tmdb-person-1.jpg"),
            new CastItem("菊地凛子", "Mako Mori", null)
        ], vm.Cast);
        Assert.Equal([
            new FactItem("导演", "吉尔莫·德尔·托罗"),
            new FactItem("编剧", "特拉维斯·比奇姆\n吉尔莫·德尔·托罗"),
            new FactItem("配乐", "拉明·贾瓦迪"),
            new FactItem("上映", "2013 年 7 月 11 日"),
            new FactItem("片长", "131 分钟"),
            new FactItem("分级", "PG-13（美国）"),
            new FactItem("出品", "美国、XX"),
            new FactItem("TMDB 评分", "6.95 · 14,063 人评分")
        ], vm.Facts);
    }

    [Fact]
    public void Show_facts_use_creators_and_episode_cards_carry_overview()
    {
        var repo = new FakeLibraryRepository();
        var summary = new LibraryTitleSummary(1, MediaKind.Tv, "权力的游戏", 2011, T0, 1, [5]) { ReleaseDate = "2011-04-17" };
        repo.AddTitle(new LibraryTitleDetail(summary, [
            new LibraryFileEntry("e1", @"D:\TV\S05E01.mkv", 5, 1, T0) { EpisodeName = "风暴将至", EpisodeOverview = "简介" }
        ])
        {
            SeasonCount = 8,
            Creators = ["主创甲"],
            Certification = "TV-MA",
            CertificationRegion = "ZZ"
        });
        var vm = new TitleDetailViewModel(1, repo, new MemoryHistory(), new LibraryImages(@"E:\p", @"E:\f", _ => true), _ => Untranslated);

        vm.Reload();

        Assert.False(vm.UsesTmdb);
        Assert.Null(vm.LogoPath);
        Assert.Equal([
            new FactItem("主创", "主创甲"),
            new FactItem("首播", "2011 年 4 月 17 日"),
            new FactItem("季数", "8 季"),
            new FactItem("分级", "TV-MA")
        ], vm.Facts);
        Assert.Equal("简介", Assert.Single(vm.Episodes).Overview);
    }

    [Fact]
    public void Merged_title_plays_local_by_default_and_shows_two_sources()
    {
        var (vm, _) = ServerMovie();
        Assert.Equal("local-file", vm.Primary?.MediaId);
        Assert.Equal(2, vm.Sources.Count);
        Assert.Equal("local", Assert.Single(vm.Sources, source => source.IsSelected).Key);
    }

    [Fact]
    public void Choosing_server_source_is_remembered()
    {
        var (vm, repo) = ServerMovie();
        Assert.True(vm.SelectSource("42"));
        Assert.Equal("42", repo.GetTitle(1)?.PreferredSource);
        Assert.Equal("remote-file", vm.Primary?.MediaId);
    }

    [Fact]
    public void Missing_local_falls_back_with_hint()
    {
        var (vm, _) = ServerMovie(localExists: false);
        Assert.Equal("remote-file", vm.Primary?.MediaId);
        Assert.Equal("本地文件找不到了，改放服务器上的这一份", vm.SourceHint);
        Assert.False(vm.Sources[0].IsAvailable);
    }

    [Fact]
    public void Server_only_title_hides_rematch()
    {
        var (vm, _) = ServerMovie(local: false);
        Assert.Equal("资料来自服务器‘Test’；要修改请在服务器上重新识别", vm.ServerMetadataNote);
        Assert.Single(vm.Sources);
    }

    [Fact]
    public void Offline_server_disables_play()
    {
        var (vm, _) = ServerMovie(local: false, state: ServerState.Offline);
        Assert.Null(vm.Primary);
        Assert.Equal("服务器离线", vm.PrimaryLabel);
        Assert.True(vm.IsServerOffline);
        Assert.False(vm.SelectSource("42"));
    }

    [Theory]
    [InlineData(AvailabilityKind.MissingFile, "找不到源文件")]
    [InlineData(AvailabilityKind.FolderUnavailable, "文件夹无法访问")]
    [InlineData(AvailabilityKind.NeedsRepick, "需要重新选择文件")]
    public void Unavailable_local_file_says_why_and_is_not_server_offline(AvailabilityKind kind, string reason)
    {
        var repo = new FakeLibraryRepository();
        const string localPath = "cinegloss-local://5/Movies/Sample.mkv";
        var summary = new LibraryTitleSummary(1, MediaKind.Movie, "Sample", 2026, T0, 1, []);
        repo.AddTitle(new(summary, [new LibraryFileEntry("m1", localPath, null, null, T0)]));
        var availability = new FixedAvailability(kind);
        var vm = new TitleDetailViewModel(1, repo, new MemoryHistory(), new LibraryImages(@"E:\p", @"E:\f", _ => true),
            _ => Untranslated, availability, new MediaServerStates(), _ => false);

        vm.Reload();

        Assert.Equal(reason, vm.PrimaryLabel);
        Assert.Null(vm.Primary);
        Assert.False(vm.IsServerOffline);
        var source = Assert.Single(vm.Sources);
        Assert.Equal("Movies/Sample.mkv", source.Location);
        Assert.Equal(reason, source.Specification);
    }

    [Fact]
    public void Server_titles_name_the_rating_and_the_source_without_tmdb()
    {
        var repo = new FakeLibraryRepository();
        var summary = new LibraryTitleSummary(1, MediaKind.Movie, "Sample", 2026, T0, 1, []) { Rating = 7.8 };
        repo.AddTitle(new(summary, [new LibraryFileEntry("m1", "server://test/movie", null, null, T0) { ServerId = 42 }])
        {
            IsServerSource = true,
            ServerName = "Test"
        });
        var vm = new TitleDetailViewModel(1, repo, new MemoryHistory(), new LibraryImages(@"E:\p", @"E:\f", _ => true),
            _ => Untranslated, new TestMediaAvailability(_ => true), new MediaServerStates(), _ => true);

        vm.Reload();

        Assert.Equal("Test", vm.MetadataServerName);
        Assert.Equal("评分", Assert.Single(vm.Facts).Label);
    }

    private sealed class FixedAvailability(AvailabilityKind kind) : IMediaAvailability
    {
        public MediaAvailability Check(string path) => new(kind);
    }

    private static (TitleDetailViewModel ViewModel, FakeLibraryRepository Repository) ServerMovie(
        bool local = true, bool localExists = true, ServerState state = ServerState.Online)
    {
        var repo = new FakeLibraryRepository();
        var summary = new LibraryTitleSummary(1, MediaKind.Movie, "Sample Movie", 2026, T0, local ? 2 : 1, []);
        var files = new List<LibraryFileEntry>();
        if (local)
            files.Add(new("local-file", @"D:\Movie.mkv", null, null, T0));
        files.Add(new("remote-file", "server://test/movie", null, null, T0) { ServerId = 42 });
        repo.AddTitle(new(summary, files) { IsServerSource = !local, ServerName = "Test" });
        var states = new MediaServerStates();
        states.Set(new(42, "server", "Test", ServerKind.Jellyfin, state));
        var vm = new TitleDetailViewModel(1, repo, new MemoryHistory(), new LibraryImages(@"E:\p", @"E:\f", _ => true),
            _ => Untranslated, new TestMediaAvailability(_ => localExists), states, _ => localExists);
        vm.Reload();
        return (vm, repo);
    }

    private static LibraryTitleDetail MakeShow()
    {
        var summary = new LibraryTitleSummary(1, MediaKind.Tv, "Sample Show", 2015, T0, 2, [1]);
        return new LibraryTitleDetail(summary, [
            new LibraryFileEntry("e1", @"D:\TV\S01E01.mkv", 1, 1, T0),
            new LibraryFileEntry("e2", @"D:\TV\S01E02.mkv", 1, 2, T0.AddMinutes(1))
        ]);
    }
}
