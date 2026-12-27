Window motion recording helper
==============================

Run `scripts/record-window-motion.ps1` in PowerShell 7 with explicit `-FFmpegPath`, `-TargetPID`, `-ExpectedExe`, and `-OutputFile` absolute paths. The output directory must exist and the output/evidence paths must be fresh. `-Seconds` defaults to 30 and accepts 1–120. Start with `-ValidateOnly`; this invokes only FFmpeg filter help, validates the running target identity, and writes validation evidence. Choose another fresh output path for capture.

The helper captures the verified process main HWND through FFmpeg Windows.Graphics.Capture. It never falls back to display capture. The executable path, process start time and HWND are rechecked immediately before capture. There remains an unavoidable small race between that check and FFmpeg opening the HWND. No title/executable matching or desktop selection is passed to FFmpeg.

The actual composed window is captured without changing WPF rendering settings. Frames are downloaded for ultrafast x264 encoding, padded to even dimensions and written to MP4 without audio. The maximum acquisition rate is 60, not a guarantee of 60 independent frames. Capture timestamps are rebased to the first frame with `setpts=PTS-STARTPTS`; their spacing is retained using variable frame rate. No accelerated replay or fixed-rate screenshot sequence is created. Separate owned popup windows may be absent.

Closing the target window makes gfxcapture return EOF. Press Q in the script console to request graceful FFmpeg completion. The helper also requests completion at the wall-clock limit; it permits up to 15 seconds to finalize before terminating only the encoder. It never terminates the target application. A stalled encoder is a failure and may leave an incomplete MP4.

Alongside the MP4 are validation help, encoder log and JSON metadata with target identity, times, exit status and documentation links. FFprobe (by default beside FFmpeg, or explicitly supplied with `-FFprobePath`) must inspect the finalized file: fewer than two frames or less than 0.1 seconds fails capture. Metadata records actual duration, frame count and physical dimensions. A successful capture can be shorter than the requested wall limit; inspect these values and the interval itself before claiming coverage. Keep failed outputs as evidence. Playback/frame completeness still requires verification after recording. ValidateOnly proves filter availability and target identity, not successful GPU capture or encoding.

On 2026-11-25 the first capture stalled while finalizing; the second exited zero but contained just one frame (0.016667 seconds). Neither is motion evidence. The timestamp/inspection fix then produced `artifacts/nov25v-motion-timeline.mp4`: 19.433333 seconds, 518 frames, 1350×900 physical pixels for a 900×600 logical window. Its contact sheet confirms sphere movement and a final Downloads view, but does not itself establish the subsecond transition curve or the 150ms task feedback requirement.

References: https://ffmpeg.org/ffmpeg-filters.html#gfxcapture and https://www.ffmpeg.org/doxygen/8.1/vsrc__gfxcapture_8c_source.html
