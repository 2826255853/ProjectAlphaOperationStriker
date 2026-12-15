"""Validate a capture, make a contact sheet and encode a review copy."""
import argparse
import csv
import json
import math
from pathlib import Path
import shutil
import subprocess
import sys

ROOT = Path.home() / "Desktop" / "陷阱素材文件夹" / "CinematicWorkflow"
PLAN = Path(__file__).resolve().parents[4] / "docs" / "雷霆之后_分镜.json"


def check(ok, message):
    if not ok:
        raise ValueError(message)


def read_plan(path):
    plan = json.loads(path.read_text(encoding="utf-8-sig"))
    fps = plan["fps"]
    check(type(fps) is int and 1 <= fps <= 120, "invalid fps")
    ids, marks, cursor = set(), {}, 0
    for shot in plan["shots"]:
        name = shot["id"]
        check(name and name not in ids and shot["goal"].strip(), str(name))
        ids.add(name)
        end = round(shot["end"] * fps)
        check(cursor == round(shot["start"] * fps) < end and shot["marks"], name)
        for t in shot["marks"]:
            f = round(t * fps)
            check(cursor <= f < end and f not in marks, f"invalid mark {name} {t}")
            marks[f] = name
        cursor = end
    check(cursor == round(plan["duration"] * fps) > 0, "duration mismatch")
    names = set()
    for event in plan["events"]:
        check(event["id"] not in names and 0 <= event["at"] < plan["duration"], str(event))
        names.add(event["id"])
    return fps, cursor, marks, plan["events"]


def rows(path):
    with path.open(encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f))


def encoder():
    binary = shutil.which("ffmpeg")
    if binary:
        return binary
    sys.path.append(str(ROOT / "dependencies"))
    import imageio_ffmpeg
    return imageio_ffmpeg.get_ffmpeg_exe()


def review(folder, encode):
    from PIL import Image, ImageDraw, ImageStat
    fps, total, marks, events = read_plan(folder / "plan.json")
    span, = rows(folder / "range.csv")
    a, b, rate = (int(span[k]) for k in ("first", "limit", "rate"))
    check(0 <= a < b <= total and rate > 0, "invalid range")
    count = b - a
    check(int((folder / "complete.txt").read_text()) == count, "incomplete capture")
    frames = rows(folder / "frames.csv")
    check(len(frames) == count, "frame count mismatch")
    peak = 0
    size = None
    for i, row in enumerate(frames, a):
        check(int(row["frame"]) == i and abs(float(row["time"]) * fps-i) < .01, f"time {i}")
        dim = int(row["width"]), int(row["height"])
        size = size or dim
        check(size == dim and min(dim) > 0, f"size {i}")
        with Image.open(folder / f"{i:05}.jpg") as img:
            check(img.size == size, f"JPEG {i}")
            img.verify()
        value = float(row["peak"])
        check(math.isfinite(value) and value >= 0, f"audio {i}")
        peak = max(peak, value)
    audio = folder / "audio.f32"
    length = audio.stat().st_size
    delta = length / (8 * rate) - count / fps
    check(length > 0 and length % 8 == 0 and abs(delta) <= 1/fps, f"audio drift {delta:.5f}s")
    actual = rows(folder / "events.csv")
    issues = []
    report = [f"# 采集检查  [{a}, {b}) / {total}", "",
              f"{count} 帧 · {fps} fps · {size[0]} × {size[1]} · 原始音频差 {delta*1000:+.2f} ms · 峰值 {peak:.4f}", ""]
    if peak <= .00001 or peak >= 1:
        issues.append("静音或疑似削波")
    expected = {e["id"]: e["at"] for e in events if a <= round(e["at"]*fps) < b}
    for name, t in expected.items():
        times = [float(r["time"]) for r in actual if r["id"] == name]
        if len(times) != 1 or not abs(times[0] - t) * fps <= 1.00001:
            issues.append(f"{name} 预期 {t}s，实测 {times}")
        else:
            report.append(f"- {name} 误差 {(times[0]-t)*fps:+.2f} 帧")
    for row in actual:
        t = float(row["time"])
        if a <= round(t*fps) < b and row["id"] not in expected:
            issues.append(f"计划外事件 {row}")
    report.append(f"本区间应核对 {len(expected)} 项事件")
    selected = {i:name for i,name in sorted(marks.items()) if a <= i < b}
    if not selected:
        selected[a] = "sample"
    cols = min(3, len(selected))
    sheet = Image.new("RGB", (cols*480, math.ceil(len(selected)/cols)*302), "#16191d")
    draw = ImageDraw.Draw(sheet)
    for n, (i, name) in enumerate(selected.items()):
        x, y = n%cols*480, n//cols*302
        with Image.open(folder / (f"{i:05}." + ("png" if i in marks else "jpg"))) as img:
            check(img.size == size, f"keyframe {i}")
            img.thumbnail((476,268))
            sheet.paste(img, (x+(480-img.width)//2, y+(270-img.height)//2))
            stats = ImageStat.Stat(img.convert("L"))
            if stats.mean[0] < 2 or stats.mean[0] > 253:
                issues.append(f"检查极暗或极亮帧 {i}")
        draw.text((x+12,y+277), f"{name}   {i/fps:.3f}s    #{i}", fill="white")
    sheet.save(folder / "storyboard.jpg", quality=94)
    if encode:
        ff = encoder()
        output = folder / "review.mp4"
        subprocess.run([ff, "-loglevel","error","-y","-framerate",str(fps),"-start_number",str(a),
                        "-i",str(folder/"%05d.jpg"),"-f","f32le","-ar",str(rate),"-ac","2","-i",str(audio),
                        "-vf","pad=ceil(iw/2)*2:ceil(ih/2)*2","-c:v","libx264","-crf","17","-pix_fmt","yuv420p",
                        "-af","apad","-t",str(count/fps),"-c:a","aac","-movflags","+faststart",str(output)],check=True)
        subprocess.run([ff,"-v","error","-xerror","-i",str(output),"-map","0:v:0","-map","0:a:0","-f","null","-"],check=True)
    report.extend(["", "## 待核查" if issues else "## 采集结构通过", *["- "+s for s in issues],
                   "", "构图、运动连续性、听感及交互尚须单独验收。"])
    (folder / "report.md").write_text("\n".join(report),encoding="utf-8")
    print("\n".join(report))
    return 2 if issues else 0


if __name__ == "__main__":
    p = argparse.ArgumentParser()
    p.add_argument("folder", type=Path, nargs="?")
    p.add_argument("--encode", action="store_true")
    args = p.parse_args()
    if args.folder:
        sys.exit(review(args.folder, args.encode))
    fps, total, marks, events = read_plan(PLAN)
    print(f"PLAN OK: {total} frames, {len(marks)} marks, {len(events)} events")

