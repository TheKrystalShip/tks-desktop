#!/usr/bin/env python3
"""Whether a model points at the control it is asked for, on photographs of real windows whose controls Windows itself placed.

  grounding.py <scenes folder> <results.jsonl> [--size fit|exact|raw] [--order image|text] [--form box|xy] [--sampling google|cold]
               [--view window|monitor] [--budget 1120] [--each 8] [--think] [--endpoint http://127.0.0.1:8081]

The scenes are collect.ps1's. Each question is asked as the harness asks it: a turn that looked at the screen and is to click. A
click counts when it lands inside the control. --size: fit is a box of 1600x1200; exact is the size the model itself works at
(whole tiles of 48 pixels, at most --budget of them), so the server resizes nothing; raw leaves it all to the server.
The key of the server is read from TKS_SUITE_MODEL_KEY_FILE. Needs Pillow. An evaluation, read by a person."""
import argparse, base64, collections, concurrent.futures, io, json, math, os, pathlib, random, re, statistics, time, urllib.request
from PIL import Image

TILE = 48
NOTE = "[The tool attached the pictures it described. They are shown to you here, for this turn only.]"
TOOLS = pathlib.Path(__file__).parents[2] / "src/Desktop/Tools"
SYSTEM = (TOOLS / "Instructions.cs").read_text().split('"""')[1]
DECLARED = (TOOLS / "DesktopTools.cs").read_text()


def words(before):
    """What the agent tells the model of the thing declared here: the first description after it."""
    return json.loads(re.search(re.escape(before) + r'.*?Description\(("(?:[^"\\]|\\.)*")\)', DECLARED, re.S)[1])

XY = {"target": {"type": "string", "description": words("record PointArgs(")},
      "x": {"type": "integer", "description": "Across the newest picture, 0 at its left edge to 1000 at its right."},
      "y": {"type": "integer", "description": "Down the newest picture, 0 at its top edge to 1000 at its bottom."}}
BOX = {"target": XY["target"],
       "box_2d": {"type": "array", "items": {"type": "integer"},
                  "description": words('JsonPropertyName("box_2d")')}}


def tool(name, description, properties):
    return {"type": "function", "function": {"name": name, "description": description,
            "parameters": {"type": "object", "properties": properties, "required": list(properties)}}}


def exact(width, height, budget):
    """The size Google scales a picture to, up or down: whole tiles that fill the budget and never pass it, the shape kept
    (transformers, image_processing_gemma4.py, get_aspect_ratio_preserving_size). At any other size the model misplaces
    things vertically."""
    by = math.sqrt(budget * TILE * TILE / (width * height))
    return max(TILE, int(width * by // TILE) * TILE), max(TILE, int(height * by // TILE) * TILE)


def prepared(picture, args):
    if args.size == "raw":
        size = picture.size
    elif args.size == "fit":
        by = min(1, 1600 / picture.width, 1200 / picture.height)
        size = int(picture.width * by), int(picture.height * by)
    else:
        size = exact(*picture.size, args.budget)
    if size != picture.size:
        picture = picture.resize(size, Image.Resampling.BICUBIC)
    data = io.BytesIO()
    picture.save(data, "PNG", compress_level=1)
    return size, "data:image/png;base64," + base64.b64encode(data.getvalue()).decode()


def ask(args, key, question, title, url):
    click = tool("click", words('[AgentTool("click"'), BOX if args.form == "box" else XY)
    look = tool("look", words('[AgentTool("look"'), {})
    image, note = {"type": "image_url", "image_url": {"url": url}}, {"type": "text", "text": NOTE}
    said = f"The picture shows the window in front, '{title}'."
    if args.place == "result":
        shown = [{"role": "tool", "tool_call_id": "a", "content": [image, {"type": "text", "text": said}]}]
    else:
        shown = [{"role": "tool", "tool_call_id": "a", "content": said},
                 {"role": "user", "content": [image, note] if args.order == "image" else [note, image]}]
    body = {"model": "gemma4-12b", "messages": [
        {"role": "system", "content": SYSTEM}, {"role": "user", "content": question},
        {"role": "assistant", "content": "", "tool_calls": [{"id": "a", "type": "function", "function": {"name": "look", "arguments": "{}"}}]},
        *shown],
        "tools": [look, click], "max_tokens": 1500 if args.think else 300, "seed": 7, "cache_prompt": True,
        "chat_template_kwargs": {"enable_thinking": args.think}}
    body |= {"temperature": 1.0, "top_p": 0.95, "top_k": 64} if args.sampling == "google" else {"temperature": 0.3}
    request = urllib.request.Request(args.endpoint + "/v1/chat/completions", json.dumps(body).encode(),
                                     {"Content-Type": "application/json", "Authorization": "Bearer " + key})
    started = time.time()
    with urllib.request.urlopen(request, timeout=180) as answer:
        reply = json.load(answer)
    calls = reply["choices"][0]["message"].get("tool_calls") or []
    try:
        given = next(json.loads(c["function"]["arguments"]) for c in calls if c["function"]["name"] == "click")
        if args.form == "box":
            y1, x1, y2, x2 = (float(v) for v in given["box_2d"])
            point = (x1 + x2) / 2, (y1 + y2) / 2
        else:
            point = float(given["x"]), float(given["y"])
    except (StopIteration, KeyError, ValueError, TypeError):
        given, point = calls or reply["choices"][0]["message"].get("content"), None
    return point, given, reply["usage"]["prompt_tokens"], time.time() - started


def main():
    p = argparse.ArgumentParser()
    p.add_argument("scenes"); p.add_argument("out")
    p.add_argument("--size", default="exact"); p.add_argument("--place", default="user"); p.add_argument("--order", default="image"); p.add_argument("--form", default="box")
    p.add_argument("--sampling", default="google"); p.add_argument("--view", default="window"); p.add_argument("--budget", type=int, default=1120)
    p.add_argument("--each", type=int, default=8); p.add_argument("--think", action="store_true"); p.add_argument("--jobs", type=int, default=2)
    p.add_argument("--endpoint", default="http://127.0.0.1:8081")
    args = p.parse_args()
    key = open(os.environ.get("TKS_SUITE_MODEL_KEY_FILE", os.path.expanduser("~/.config/tks-assistant-suite/model-key"))).read().strip()
    work = []
    for path in sorted(pathlib.Path(args.scenes).glob("*.json")):
        scene = json.loads(path.read_text("utf-8-sig"))
        w = scene["window"]
        names = collections.Counter(c["name"].strip().lower() for c in scene["controls"])
        # One control of a name, short enough to be read off the screen, not a scroll arrow no one names.
        fit = [c for c in scene["controls"] if names[c["name"].strip().lower()] == 1 and 2 <= len(c["name"]) <= 60 and "\n" not in c["name"]]
        random.Random(scene["scene"]).shuffle(fit)
        screen = Image.open(path.with_suffix(".png")).convert("RGB")
        area = (w["x"], w["y"], w["x"] + w["width"], w["y"] + w["height"]) if args.view == "window" else (0, 0, *screen.size)
        size, url = prepared(screen.crop(area), args)
        work += [(scene, c, area, size, url) for c in fit[:args.each]]

    def one(item):
        scene, control, area, size, url = item
        point, given, tokens, took = ask(args, key, f'Click "{control["name"]}".', scene["title"], url)
        row = {"scene": scene["scene"], "name": control["name"], "kind": control["kind"], "size": size, "tokens": tokens, "seconds": round(took, 1), "given": given, "hit": False}
        if point:
            x, y = area[0] + point[0] * (area[2] - area[0]) / 1000, area[1] + point[1] * (area[3] - area[1]) / 1000
            dx = max(control["x"] - x, 0, x - control["x"] - control["width"]); dy = max(control["y"] - y, 0, y - control["y"] - control["height"])
            row |= {"hit": dx == 0 and dy == 0, "off": round(math.hypot(dx, dy)), "offY": round(y - control["y"] - control["height"] / 2)}
        return row

    with concurrent.futures.ThreadPoolExecutor(args.jobs) as pool:
        rows = list(pool.map(one, work))
    with open(args.out, "w") as out:
        out.writelines(json.dumps(r, ensure_ascii=False) + "\n" for r in rows)
    by = collections.defaultdict(list)
    for r in rows:
        by[r["scene"]].append(r["hit"])
    off = [r["off"] for r in rows if "off" in r and not r["hit"]]
    print(f'{args.view:7} {args.size:5} {args.order:5} {args.place:6} {args.form:3} {args.sampling:6} {"think" if args.think else "":5} hits {sum(r["hit"] for r in rows):3}/{len(rows)} '
          f'= {100 * sum(r["hit"] for r in rows) / len(rows):.0f}%  no point {sum("off" not in r for r in rows)}  a miss is off by {statistics.median(off) if off else 0:.0f} px'
          f'  {statistics.median(r["seconds"] for r in rows)} s  ' + " ".join(f"{s}:{sum(h)}/{len(h)}" for s, h in by.items()))


if __name__ == "__main__":
    main()
