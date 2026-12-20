"""Encode uncut Unity camera frames with measured stage captions; never synthesize poses."""
import argparse
import json
from pathlib import Path
import subprocess


def stamp(seconds):
    milliseconds = round(seconds * 1000)
    hours, milliseconds = divmod(milliseconds, 3600000)
    minutes, milliseconds = divmod(milliseconds, 60000)
    seconds, milliseconds = divmod(milliseconds, 1000)
    return f"{hours:02}:{minutes:02}:{seconds:02},{milliseconds:03}"


def ass_stamp(seconds):
    value = stamp(seconds).replace(",", ".")[:-1]
    return str(int(value[:2])) + value[2:]


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("run", type=Path)
    parser.add_argument("--ffmpeg", default=r"E:\Tools\ffmpeg\bin\ffmpeg.exe")
    parser.add_argument("--split-tracks", action="store_true", help="Export two continuous segments at the labelled 24s interaction reset.")
    args = parser.parse_args()
    run = args.run.resolve()
    observation = json.loads((run / "Functional_Observation.json").read_text(encoding="utf-8-sig"))
    frames = sorted((run / "Frames").glob("*.png"))
    if not frames or any(frame.stem != f"{index:05}" for index, frame in enumerate(frames)):
        raise RuntimeError("Recording must contain contiguous original camera frames.")
    duration = len(frames) / 10
    samples = observation["trajectory"]
    captions = []
    events = []
    for second in range(int(duration) + 1):
        if second >= duration:
            break
        sample = min(samples, key=lambda row: abs(row["time"] - (second + .04)))
        label = (f"ACTUAL UNITY PLAY MODE / SCRIPTED INPUT / ENGINEERING PENDING\n"
                 f"{second:.1f}s | {sample['stage']} | A: {sample['state']} | grips: {sample['grips']}\n"
                 f"Anchor A/B: {sample['anchor'] * 1000:.1f}/{sample['targetAnchor'] * 1000:.1f} mm")
        if sample["stage"] == "ExplicitInteractionResetSettle":
            label += "\nEXPLICIT SCENARIO RESET - both actors repositioned for interaction test"
        if observation.get("abort") and second + 1 >= duration:
            label += f"\nRUN ABORTED: structural separation {observation['maxAnchor'] * 1000:.1f} mm"
        captions.append(f"{len(captions) + 1}\n{stamp(second)} --> {stamp(min(second + 1, duration))}\n{label}\n")
        events.append(f"Dialogue: 0,{ass_stamp(second)},{ass_stamp(min(second + 1, duration))},Default,,0,0,0,," + label.replace("\n", r"\N"))
    (run / "Recording.srt").write_text("\n".join(captions), encoding="utf-8")
    (run / "Recording.ass").write_text(
        "[Script Info]\nScriptType: v4.00+\nPlayResX: 960\nPlayResY: 600\nWrapStyle: 0\n"
        "[V4+ Styles]\nFormat: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding\n"
        "Style: Default,Arial,19,&H00FFFFFF,&H00FFFFFF,&H00000000,&H80000000,0,0,0,0,100,100,0,0,1,1,1,8,12,12,10,1\n"
        "[Events]\nFormat: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text\n" + "\n".join(events), encoding="utf-8")
    subprocess.run([args.ffmpeg, "-hide_banner", "-loglevel", "warning", "-y", "-framerate", "10",
                    "-i", "Frames/%05d.png", "-vf",
                    "ass=Recording.ass",
                    "-c:v", "libx264", "-crf", "20", "-pix_fmt", "yuv420p", "-movflags", "+faststart",
                    "Continuous_Gameplay.mp4"], cwd=run, check=True)
    if args.split_tracks:
        if duration <= 24 or not any(r["stage"] == "ExplicitInteractionResetSettle" for r in samples):
            raise RuntimeError("Expected labelled interaction reset at 24s.")
        tracks = []
        for name, start, length in (("A_Locomotion_Continuous.mp4", 0, 24),
                                    ("B_Interaction_Continuous.mp4", 24, duration - 24)):
            subprocess.run([args.ffmpeg, "-hide_banner", "-loglevel", "warning", "-y",
                            "-ss", str(start), "-i", "Continuous_Gameplay.mp4", "-t", str(length),
                            "-c:v", "libx264", "-crf", "20", "-pix_fmt", "yuv420p", "-movflags", "+faststart", name],
                           cwd=run, check=True)
            tracks.append({"file": name, "originalStartSeconds": start, "durationSeconds": length, "cutsWithinTrack": 0})
        (run / "Video_Provenance.json").write_text(json.dumps({"source": "Original Unity camera frames with scripted input",
            "boundary": "Explicit scenario reset at 24 seconds", "tracks": tracks}, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({"file": str(run / "Continuous_Gameplay.mp4"), "frames": len(frames),
                      "simulationSeconds": duration, "cuts": 0, "source": "original Unity camera PNG sequence"}))


if __name__ == "__main__":
    main()
