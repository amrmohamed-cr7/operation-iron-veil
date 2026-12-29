import json, urllib.request

MODELS = ["old_military_crate","concrete_road_barrier","barrel_03","metal_trash_can","old_tyre",
          "modular_chainlink_fence","street_lamp_01","modular_industrial_pipes_01","wooden_crate_02",
          "flood_lights","water_manhole_cover","security_light"]
TEXTURES = ["Concrete034","Concrete048","Metal032","Ground054","Asphalt012"]
HDRI = "kloofendal_48d_partly_cloudy_puresky"
AUDIO = ["https://opengameart.org/sites/default/files/01-footstep_0.ogg",
         "https://opengameart.org/sites/default/files/02-footstep.ogg",
         "https://opengameart.org/sites/default/files/03-footstep.ogg",
         "https://opengameart.org/sites/default/files/04-footstep.ogg",
         "https://opengameart.org/sites/default/files/05-footstep.ogg",
         "https://opengameart.org/sites/default/files/06-footstep.ogg"]

UA = {"User-Agent": "Mozilla/5.0 (X11; Linux x86_64) Chrome/120"}

def get(url):
    req = urllib.request.Request(url, headers=UA)
    with urllib.request.urlopen(req, timeout=30) as r:
        return json.load(r)

entries = []
for m in MODELS:
    d = get("https://api.polyhaven.com/files/" + m)
    fbx = d["fbx"]["2k"]["fbx"]
    entries.append({"url": fbx["url"], "dest": "Assets/_Project/Art/Models/%s/%s_2k.fbx" % (m, m),
                    "license": "CC0", "author": "Poly Haven", "source": "https://polyhaven.com/a/" + m})
    seen = set()
    for key, val in d.items():
        if not isinstance(val, dict) or "2k" not in val:
            continue
        for fmt, info in val["2k"].items():
            if not isinstance(info, dict) or "url" not in info:
                continue
            name = info["url"].split("/")[-1]
            if not name.endswith(".jpg"):
                continue
            if "_diff" not in name and "_nor_dx" not in name:
                continue
            if name in seen:
                continue
            seen.add(name)
            entries.append({"url": info["url"], "dest": "Assets/_Project/Art/Models/%s/%s" % (m, name),
                            "license": "CC0", "author": "Poly Haven", "source": "https://polyhaven.com/a/" + m})
for t in TEXTURES:
    entries.append({"url": "https://ambientcg.com/get?file=%s_2K-JPG.zip" % t,
                    "dest": "Assets/_Project/Art/Textures/%s.zip" % t, "unzip": "Assets/_Project/Art/Textures/%s" % t,
                    "license": "CC0", "author": "ambientCG (Lennart Demes)", "source": "https://ambientcg.com/view?id=" + t})
h = get("https://api.polyhaven.com/files/" + HDRI)
entries.append({"url": h["hdri"]["2k"]["hdr"]["url"], "dest": "Assets/_Project/Art/Sky/%s_2k.hdr" % HDRI,
                "license": "CC0", "author": "Poly Haven (Greg Zaal)", "source": "https://polyhaven.com/a/" + HDRI})
for i, u in enumerate(AUDIO):
    entries.append({"url": u, "dest": "Assets/_Project/Art/Audio/Footsteps/footstep_%02d.ogg" % (i + 1),
                    "license": "CC0", "author": "OpenGameArt contributor", "source": "https://opengameart.org/content/footsteps-0"})

out = {"generated": "2026-12-29", "entries": entries}
open("assets/manifest.json", "w").write(json.dumps(out, indent=1))
print(len(entries), "entries")
print("total bytes est:", sum(e.get("size", 0) for e in entries))
