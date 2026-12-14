"""Explicit opt-in qualification using only the synthetic WPF smoke corpus."""
import time
start = time.perf_counter()
import os
import sys
import json
import subprocess
import threading
import ctypes as ct
from pathlib import Path

repo = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(repo / "engines" / "document_intelligence"))
import worker

corpus = repo / "artifacts" / "phase3" / "corpus"
photo = sys.argv[1:] == ["photo"]
out = corpus.parent / ("photo.json" if photo else "cpu.json")
truth = json.loads((corpus/"truth.json").read_text())
session = worker.layout_session()
report = {"startup": time.perf_counter()-start, "pages":{}}
print("startup", report["startup"], flush=True)
kernel = ct.WinDLL("kernel32", use_last_error=True)
ps = ct.WinDLL("psapi", use_last_error=True)
current = ct.c_void_p(-1)
child = None
cpu = 0
peak = 0
running = True
original = subprocess.Popen


def memory(handle):
    buf = (ct.c_size_t * 12)()
    if not ps.GetProcessMemoryInfo(handle, ct.byref(buf), ct.sizeof(buf)):
        return 0
    return buf[2]


def watch():
    global peak
    while running:
        p=child
        peak = max(peak,memory(current)+(memory(p) if p else 0))
        time.sleep(.05)


class Process(original):
    def __init__(self,*args,**kwargs):
        global child
        super().__init__(*args,**kwargs)
        child = ct.c_void_p(int(self._handle))

    def communicate(self,*args,**kwargs):
        global child,cpu
        try:
            return super().communicate(*args,**kwargs)
        finally:
            ticks = [ct.c_longlong() for _ in range(4)]
            if kernel.GetProcessTimes(child,*[ct.byref(t) for t in ticks]):
                cpu += (ticks[2].value + ticks[3].value)/1e7
            child = None


def distance(a,b):
    row=list(range(len(b)+1))
    for i,c in enumerate(a):
        line=[i+1]
        for j,d in enumerate(b):
            line.append(min(line[-1]+1,row[j+1]+1,row[j]+(c!=d)))
        row=line
    return row[-1]


def norm(text):
    return " ".join(text.split())


subprocess.Popen=Process
threading.Thread(target=watch,daemon=True).start()
for key in sys.argv[1:] or [*truth,"english-warm"]:
    name=key.split("-")[0]
    before=time.perf_counter()
    peak=0
    base=cpu+time.process_time()
    try:
        path = corpus/("Biblia_20.jpg" if photo else name+".png")
        page=worker.extract(session,path.read_bytes(),{"Rotation":270} if name=="rotated" else {})
        blocks=[(b["kind"],b.get("text","")[:5000]) for b in page["blocks"]]
        value=norm(" ".join(t for _,t in blocks))
        if photo:
            item={"regions":[(kind,len(text)) for kind,text in blocks],"damaged":value.count("\ufffd")}
        else:
            expected=norm(" ".join(truth[name]))
            item={"blocks":blocks,"errors":distance(expected,value),"characters":len(expected),
                  "missingLines":sum(norm(t) not in value for t in truth[name])}
    except Exception as ex:
        item={"error":type(ex).__name__}
    seconds=time.perf_counter()-before
    item.update(seconds=seconds,peakMiB=peak/1048576,cpuPercent=100*(cpu+time.process_time()-base)/seconds/os.cpu_count())
    report["pages"][key]=item
    out.write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding="utf8")
    print(key, json.dumps(item)[:350], flush=True)
running=False
