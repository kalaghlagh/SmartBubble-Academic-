"""Local page worker. stdin/stdout use bounded JSON lines, with no user-supplied paths."""
import base64
from contextlib import nullcontext
import io
import os
import json
import math
import subprocess
import sys
import tempfile
import time
from pathlib import Path
from importlib.metadata import version

import numpy as np
import onnxruntime as ort
from PIL import Image, ImageFilter, ImageOps, ImageEnhance

ROOT = Path(sys.prefix).parent
MODELS = Path(os.environ.get('STUDIO_MODELS',ROOT))
MODEL = MODELS / "PaddleOCR-VL-1.8-GGUF.gguf"
PROJECTOR = MODELS / "PaddleOCR-VL-1.8-GGUF-mmproj.gguf"
CLI = ROOT / "bin" / "llama-mtmd-cli.exe"
LABELS = ("abstract algorithm aside_text chart content display_formula doc_title "
          "figure_title footer footer_image footnote formula_number header header_image "
          "image inline_formula number paragraph_title reference reference_content seal "
          "table text vertical_text vision_footnote").split()
PROMPTS = {"display_formula": "Formula Recognition:", "inline_formula": "Formula Recognition:",
           "table": "Table Recognition:"}
Image.MAX_IMAGE_PIXELS = 32000000


def layout_session():
    options = ort.SessionOptions()
    options.log_severity_level = 3
    options.intra_op_num_threads = 4
    options.inter_op_num_threads = 1
    return ort.InferenceSession(str(MODELS / "inference.onnx"), options, providers=["CPUExecutionProvider"])


def prepare(data, options):
    im = Image.open(io.BytesIO(data))
    if im.width * im.height > 32000000 or im.format not in ("PNG","JPEG","TIFF","BMP","GIF","WEBP"):
        raise ValueError("Image size or format")
    im = ImageOps.exif_transpose(im).convert("RGB")
    im.thumbnail((2000, 2600), Image.Resampling.LANCZOS)
    angle = options.get("Deskew", 0)
    rotation = options.get("Rotation", 0)
    if not -10 <= angle <= 10 or rotation not in (0,90,180,270):
        raise ValueError("Rotation")
    if rotation or angle:
        im = im.rotate(-rotation-angle, expand=True, fillcolor="white", resample=Image.Resampling.BICUBIC)
    if options.get("Contrast"):
        im = ImageEnhance.Contrast(im).enhance(1.15)
    if options.get("Denoise"):
        im = im.filter(ImageFilter.MedianFilter(3))
    return im


def regions(session, im):
    w,h = im.size
    tensor = np.asarray(im.resize((800,800),Image.Resampling.BICUBIC),dtype=np.float32) / 255.0
    feed = {"image":tensor.transpose(2,0,1)[None],
            "scale_factor":np.array([[800/h,800/w]],dtype=np.float32),
            "im_shape":np.array([[800,800]],dtype=np.float32)}
    out = session.run(None,{x.name:feed[x.name] for x in session.get_inputs()})
    # V4 returns class, confidence, four corners and separate query/order tensors.
    boxes, counts, queries, order = out[:4]
    kept = {}
    # Prefer complete line regions over inline math nested in those lines.
    candidates = zip(boxes[:int(counts[0])], queries[0])
    for row, query in sorted(candidates, key=lambda pair: pair[0][0] == 15):
        idx, score = row[:2]
        query = int(query)
        if query in kept or not 0 <= int(idx) < len(LABELS) or not .35 <= score <= 1:
            continue
        xs, ys = row[2::2], row[3::2]
        box = (max(0,int(min(xs))-4), max(0,int(min(ys))-4),
               min(w,math.ceil(max(xs))+4), min(h,math.ceil(max(ys))+4))
        l,t,r,b = box
        if r <= l or b <= t:
            continue
        def duplicate(previous):
            x,y,u,v = previous
            overlap = max(0,min(u,r)-max(l,x))*max(0,min(v,b)-max(t,y))
            return overlap > .8 * min((u-x)*(v-y),(r-l)*(b-t))
        if not any(duplicate(prev[1]) for prev in kept.values()):
            kept[query] = (LABELS[int(idx)],box,float(score))
    def rank(q):
        return (sum(order[0,j,q] > 0 for j in kept), kept[q][1][1])
    result = [kept[q] for q in sorted(kept,key=rank)]
    if len(result) > 60:
        raise ValueError("Too many regions")
    return result or [("text",(0,0,w,h),None)]


def recognize(im, kind):
    scratch = os.environ.get("STUDIO_CROP")
    with (nullcontext(scratch) if scratch else tempfile.TemporaryDirectory()) as folder:
        path = Path(folder)/"crop.png"
        im.thumbnail((1200,1200), Image.Resampling.LANCZOS)
        im.save(path)
        # mtmd inserts IMAGE_START/END. Supply the model's one-turn text framing.
        template = r"{{ '<|begin_of_sentence|>User: ' + messages[0]['content'] + '\nAssistant:\n' }}"
        args = [str(CLI),"--jinja","--chat-template",template,"--offline","--no-warmup","-t","6","-ngl","0","-c","3072",
                "--temp","0","-n","1024","-m",str(MODEL),"--mmproj",str(PROJECTOR),
                "--image",str(path),"-p",PROMPTS.get(kind,"OCR:")]
        try:
            result = subprocess.run(args, stdin=subprocess.DEVNULL, capture_output=True, timeout=150,
                                    creationflags=subprocess.CREATE_NO_WINDOW, cwd=CLI.parent)
        finally:
            path.unlink(missing_ok=True)
        if result.returncode:
            raise RuntimeError("Recognition failed")
        value = result.stdout.decode("utf8", errors="replace").strip()
        if not value or len(value)>32000:
            raise ValueError("Recognition output")
        return value


def extract(session, data, options):
    start = time.perf_counter()
    im = prepare(data,options)
    blocks = []
    for kind,box,score in regions(session,im):
        crop = im.crop(box)
        obj = dict(kind=kind,box=box,layoutScore=score)
        if kind in ("image","chart","header_image","footer_image"):
            png = io.BytesIO()
            crop.thumbnail((900,900))
            crop.save(png,format="PNG")
            obj["png"] = base64.b64encode(png.getvalue()).decode()
        else:
            obj["text"] = recognize(crop,kind)
        blocks.append(obj)
    return dict(size=im.size,blocks=blocks,seconds=time.perf_counter()-start)


def main():
    for line in Path(__file__).with_name("requirements.txt").read_text(encoding="utf-8-sig").splitlines():
        package, pin = line.split()[0].split("==")
        if version(package) != pin:
            raise RuntimeError("Dependency mismatch")
    session = layout_session()
    while line := sys.stdin.buffer.readline(48000000):
        try:
            request = json.loads(line)
            if request == {"op":"quit"}:
                return
            if request == {"op":"health"}:
                response = dict(ready=all(p.is_file() for p in (MODEL,PROJECTOR,CLI)),ort=ort.__version__)
            elif set(request)=={"op","data","options"} and request["op"]=="page":
                response = extract(session,base64.b64decode(request["data"],validate=True),request["options"])
            else:
                raise ValueError("Command")
            data = json.dumps(response,allow_nan=False)
            if len(data)>16000000:
                raise ValueError("Result size")
            print(data,flush=True)
        except Exception as error:
            print(json.dumps({"error":type(error).__name__}),flush=True)


if __name__ == "__main__":
    main()
