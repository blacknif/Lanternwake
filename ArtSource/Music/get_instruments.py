# Lanternwake - get_instruments.py
# Fetches the real instrument recordings compose.py plays: Versilian Studios' VSCO 2 Community Edition and VCSL, both CC0
# (free for any use, no credit needed). Only the ones the pieces use. They go in samples/, which git leaves out.
#   python get_instruments.py
import json, os, re, urllib.parse, urllib.request
from concurrent.futures import ThreadPoolExecutor
HERE = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.join(HERE, "samples")
WANT = [  # instrument, library, which files
    ("Piano", "VCSL", r"Grand Piano, Steinway B/Sus/.*_vl[13]_rr1"), ("Harp", "VSCO-2-CE", r"^Strings/Harp/"),
    ("Violin", "VSCO-2-CE", r"^Strings/Solo Violin/Arco Vib/"), ("Violins", "VSCO-2-CE", r"^Strings/Violin Section/susVib/"),
    ("Violas", "VSCO-2-CE", r"^Strings/Viola Section/susvib/"), ("Cellos", "VSCO-2-CE", r"^Strings/Cello Section/susvib/"),
    ("PizzHigh", "VSCO-2-CE", r"^Strings/Violin Section/Pizz/"), ("PizzLow", "VSCO-2-CE", r"^Strings/Cello Section/pizzT/"),
    ("Flute", "VSCO-2-CE", r"^Woodwinds/Flute/susvib/"), ("Clarinet", "VSCO-2-CE", r"^Woodwinds/Clarinet/susLong/"),
    ("Timpani", "VSCO-2-CE", r"^Percussion/Timpani/Timpani\d_Hit"), ("Glock", "VSCO-2-CE", r"^Percussion/Glock/"),
]
def fetch(url):
    return urllib.request.urlopen(urllib.request.Request(url, headers={"User-Agent": "sample-fetch/1.0"}), timeout=90).read()
if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True); open(os.path.join(OUT, ".gitignore"), "w").write("*\n")
    trees = {lib: [t for t in json.loads(fetch(f"https://api.github.com/repos/sgossner/{lib}/git/trees/master?recursive=1"))["tree"] if t["type"] == "blob"] for lib in ("VSCO-2-CE", "VCSL")}
    jobs = []
    for name, lib, pick in WANT:
        files = [t for t in trees[lib] if re.search(pick, t["path"]) and t["path"].lower().endswith(".wav")]
        print(name, len(files), f"{sum(t['size'] for t in files) / 1e6:.0f} MB", flush=True)
        jobs += [(os.path.join(OUT, name, t["path"].rsplit("/", 1)[1]), f"https://raw.githubusercontent.com/sgossner/{lib}/master/" + urllib.parse.quote(t["path"]), t["size"]) for t in files]
    def get(job):
        path, url, size = job
        if os.path.exists(path) and os.path.getsize(path) == size: return 0
        os.makedirs(os.path.dirname(path), exist_ok=True)
        for tries in range(3):
            try:
                data = fetch(url)
                if len(data) == size: open(path, "wb").write(data); return size
            except OSError: pass
        print("missed", path); return 0
    with ThreadPoolExecutor(8) as pool: print(f"fetched {sum(pool.map(get, jobs)) / 1e6:.0f} MB")
