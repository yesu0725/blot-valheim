"""Print the CharacterDrop tables of FrozenKing (all phases) and the seven vanilla bosses."""
import os

import UnityPy

BUNDLES = r"C:\Program Files (x86)\Steam\steamapps\common\Valheim\valheim_Data\StreamingAssets\SoftRef\Bundles"
SRC = "c4210710"
WANT = {"FrozenKing", "FrozenKing_p2", "FrozenKing_p3", "Eikthyr", "gd_king", "Bonemass", "Dragon",
        "GoblinKing", "SeekerQueen", "Fader"}

cab_to_bundle = {}
for name in os.listdir(BUNDLES):
    try:
        e = UnityPy.load(os.path.join(BUNDLES, name))
    except Exception:  # noqa: BLE001
        continue
    for key in e.files:
        for inner in getattr(e.files[key], "files", {}) or {}:
            cab_to_bundle[inner.lower()] = name

loaded = {}


def resolve(sf, fid, pid):
    if fid == 0 and pid == 0:
        return None
    if fid == 0:
        tsf = sf
    else:
        cab = os.path.basename(sf.externals[fid - 1].path).lower()
        b = cab_to_bundle.get(cab)
        if b is None:
            return f"?{cab}"
        if b not in loaded:
            loaded[b] = UnityPy.load(os.path.join(BUNDLES, b))
        tsf = next((a for a in loaded[b].assets if os.path.basename(a.name).lower() == cab), None)
        if tsf is None:
            return f"?{cab}"
    o = tsf.objects.get(pid)
    if o is None:
        return "?missing"
    if o.type.name == "GameObject":
        return o.read().m_Name
    t = o.read_typetree()
    g = t.get("m_GameObject")
    return resolve(tsf, g["m_FileID"], g["m_PathID"]) if g else t.get("m_Name")


env = UnityPy.load(os.path.join(BUNDLES, SRC))
for obj in env.objects:
    if obj.type.name != "GameObject":
        continue
    go = obj.read()
    if go.m_Name not in WANT:
        continue
    for comp in go.m_Components:
        c = comp.deref() if hasattr(comp, "deref") else comp.component.read()
        try:
            t = c.read_typetree()
        except Exception:  # noqa: BLE001
            continue
        if "m_drops" not in t:
            continue
        drops = []
        for d in t["m_drops"]:
            p = d.get("m_prefab", {})
            drops.append(f"{resolve(obj.assets_file, p.get('m_FileID', 0), p.get('m_PathID', 0))}"
                         f" {d.get('m_amountMin')}-{d.get('m_amountMax')} @{d.get('m_chance')}")
        print(f"{go.m_Name}: {'; '.join(drops)}", flush=True)
