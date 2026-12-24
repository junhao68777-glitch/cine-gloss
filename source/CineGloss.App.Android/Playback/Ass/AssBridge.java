package com.cinegloss.app;

import android.content.Context;
import androidx.media3.common.util.UnstableApi;
import androidx.media3.datasource.DataSource;
import androidx.media3.exoplayer.ExoPlayer;
import androidx.media3.exoplayer.LoadControl;
import androidx.media3.exoplayer.RenderersFactory;
import androidx.media3.exoplayer.source.DefaultMediaSourceFactory;
import androidx.media3.extractor.DefaultExtractorsFactory;
import androidx.media3.extractor.ExtractorsFactory;
import androidx.media3.ui.SubtitleView;
import io.github.peerless2012.ass.media.AssHandler;
import io.github.peerless2012.ass.media.AssHandlerConfig;
import io.github.peerless2012.ass.media.kt.AssPlayerKt;
import io.github.peerless2012.ass.media.parser.AssSubtitleParserFactory;
import io.github.peerless2012.ass.media.type.AssRenderType;
import kotlin.Unit;
import kotlin.jvm.functions.Function1;

@UnstableApi
public final class AssBridge {
    private final ExoPlayer player;
    private final AssHandler handler;
    private final SubtitleView subtitleView;

    private AssBridge(ExoPlayer player, AssHandler handler, SubtitleView subtitleView) {
        this.player = player;
        this.handler = handler;
        this.subtitleView = subtitleView;
    }

    public static AssBridge create(
            Context context,
            boolean useOpenGl,
            DataSource.Factory dataSource,
            RenderersFactory renderers,
            LoadControl loadControl) {
        AssRenderType type = useOpenGl ? AssRenderType.OVERLAY_OPEN_GL : AssRenderType.OVERLAY_CANVAS;
        AssHandler handler = new AssHandler(type, new AssHandlerConfig());
        AssSubtitleParserFactory parserFactory = new AssSubtitleParserFactory(handler);
        ExtractorsFactory extractors = AssPlayerKt.withAssMkvSupport(new DefaultExtractorsFactory(), parserFactory, handler);
        DefaultMediaSourceFactory mediaSourceFactory = new DefaultMediaSourceFactory(dataSource, extractors);
        mediaSourceFactory.setSubtitleParserFactory(parserFactory);
        RenderersFactory assRenderers = AssPlayerKt.withAssSupport(renderers, handler);
        SubtitleView subtitleView = new SubtitleView(context);
        AssPlayerKt.withAssSupport(subtitleView, handler);

        ExoPlayer player = new ExoPlayer.Builder(context, assRenderers)
                .setMediaSourceFactory(mediaSourceFactory)
                .setLoadControl(loadControl)
                .build();
        handler.init(player);
        return new AssBridge(player, handler, subtitleView);
    }

    public ExoPlayer player() {
        return player;
    }

    public SubtitleView subtitleView() {
        return subtitleView;
    }

    public void redraw(long positionUs) {
        Function1<Long, Unit> callback = handler.getVideoTimeCallback();
        if (callback != null) {
            callback.invoke(positionUs + 1);
            callback.invoke(positionUs + 2);
            callback.invoke(positionUs);
        }
    }

    public void release() {
        try {
            handler.release();
        } catch (Throwable ignored) {
        }
    }
}
