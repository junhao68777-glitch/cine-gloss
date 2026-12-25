package com.cinegloss.app;

import android.content.Context;
import android.graphics.Bitmap;
import android.net.Uri;
import android.os.SystemClock;
import androidx.media3.common.C;
import androidx.media3.common.Format;
import androidx.media3.common.MediaItem;
import androidx.media3.common.MimeTypes;
import androidx.media3.common.TrackGroup;
import androidx.media3.common.util.UnstableApi;
import androidx.media3.effect.Presentation;
import androidx.media3.exoplayer.SeekParameters;
import androidx.media3.exoplayer.source.TrackGroupArray;
import androidx.media3.inspector.MetadataRetriever;
import androidx.media3.inspector.frame.FrameExtractor;
import com.google.common.util.concurrent.ListenableFuture;
import java.io.FileOutputStream;
import java.io.IOException;
import java.util.Collections;
import java.util.concurrent.CancellationException;
import java.util.concurrent.ExecutionException;
import java.util.concurrent.Future;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.TimeoutException;
import java.util.concurrent.atomic.AtomicBoolean;
import org.json.JSONArray;
import org.json.JSONObject;

@UnstableApi
public final class ProbeBridge {
    private static final long POLL_MS = 100L;

    private final Context context;
    private final String uri;
    private final AtomicBoolean cancelled = new AtomicBoolean(false);
    private volatile Future<?> activeFuture;

    public ProbeBridge(Context context, String uri) {
        this.context = context.getApplicationContext();
        this.uri = uri;
    }

    public String tracks(long timeoutMs) throws Exception {
        ensureNotCancelled();
        long deadline = SystemClock.elapsedRealtime() + Math.max(1000L, timeoutMs);
        MediaItem item = MediaItem.fromUri(Uri.parse(uri));
        try (MetadataRetriever retriever = new MetadataRetriever.Builder(context, item).build()) {
            TrackGroupArray groups = awaitFuture(retriever.retrieveTrackGroups(), deadline);
            long durationUs = C.TIME_UNSET;
            try {
                Long dur = awaitFuture(retriever.retrieveDurationUs(), deadline);
                if (dur != null) {
                    durationUs = dur;
                }
            } catch (CancellationException ex) {
                throw ex;
            } catch (TimeoutException ex) {
                throw ex;
            } catch (Exception ignored) {
                durationUs = C.TIME_UNSET;
            }

            JSONObject root = new JSONObject();
            root.put("durationMs", durationUs != C.TIME_UNSET && durationUs > 0 ? durationUs / 1000L : -1L);
            JSONArray array = new JSONArray();
            for (int i = 0; i < groups.length; i++) {
                TrackGroup group = groups.get(i);
                if (group.length == 0) {
                    continue;
                }
                Format format = group.getFormat(0);
                JSONObject itemObj = new JSONObject();
                itemObj.put("type", MimeTypes.getTrackType(format.sampleMimeType));
                itemObj.put("mime", format.sampleMimeType != null ? format.sampleMimeType : JSONObject.NULL);
                itemObj.put("width", format.width);
                itemObj.put("height", format.height);
                itemObj.put("transfer", format.colorInfo != null ? format.colorInfo.colorTransfer : -1);
                itemObj.put("channels", format.channelCount);
                itemObj.put("language", format.language != null ? format.language : JSONObject.NULL);
                array.put(itemObj);
            }
            root.put("tracks", array);
            return root.toString();
        }
    }

    public long frame(long positionMs, int height, String jpegPath, long timeoutMs) throws Exception {
        ensureNotCancelled();
        long deadline = SystemClock.elapsedRealtime() + Math.max(1000L, timeoutMs);
        MediaItem item = MediaItem.fromUri(Uri.parse(uri));
        FrameExtractor.Builder builder = new FrameExtractor.Builder(context, item)
                .setSeekParameters(SeekParameters.CLOSEST_SYNC);
        if (height > 0) {
            builder.setEffects(Collections.singletonList(Presentation.createForHeight(height)));
        }
        try (FrameExtractor extractor = builder.build()) {
            ListenableFuture<FrameExtractor.Frame> future = extractor.getFrame(Math.max(0L, positionMs));
            FrameExtractor.Frame extracted = awaitFuture(future, deadline);
            Bitmap bitmap = extracted.bitmap;
            try (FileOutputStream out = new FileOutputStream(jpegPath)) {
                if (!bitmap.compress(Bitmap.CompressFormat.JPEG, 85, out)) {
                    throw new IOException("JPEG compression failed.");
                }
                out.flush();
            } finally {
                bitmap.recycle();
            }
            return extracted.presentationTimeMs;
        }
    }

    public void cancel() {
        cancelled.set(true);
        Future<?> future = activeFuture;
        if (future != null) {
            future.cancel(true);
        }
    }

    private void ensureNotCancelled() throws CancellationException {
        if (cancelled.get()) {
            throw new CancellationException("Probe cancelled.");
        }
    }

    private <T> T awaitFuture(Future<T> future, long deadline) throws Exception {
        activeFuture = future;
        try {
            while (true) {
                if (cancelled.get()) {
                    future.cancel(true);
                    throw new CancellationException("Probe cancelled.");
                }
                long remaining = deadline - SystemClock.elapsedRealtime();
                if (remaining <= 0L) {
                    future.cancel(true);
                    throw new TimeoutException("Probe stage timed out.");
                }
                long waitMs = Math.min(POLL_MS, remaining);
                try {
                    return future.get(waitMs, TimeUnit.MILLISECONDS);
                } catch (TimeoutException ignored) {
                    // Continue polling cancellation flag and deadline.
                } catch (ExecutionException ex) {
                    Throwable cause = ex.getCause();
                    if (cause instanceof Exception) {
                        throw (Exception) cause;
                    }
                    throw ex;
                }
            }
        } finally {
            activeFuture = null;
        }
    }
}
