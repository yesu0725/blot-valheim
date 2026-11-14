"""List every Character component with m_boss or m_defeatSetGlobalKey set, from the game bundles."""
import os

import UnityPy

BUNDLES = r"C:\Program Files (x86)\Steam\steamapps\common\Valheim\valheim_Data\StreamingAssets\SoftRef\Bundles"
FIELD = "m_defeatSetGlobalKey"


def node_has(node, name):
    stack = [node]
    while stack:
        n = stack.pop()
        if getattr(n, "m_Name", None) == name:
            return True
        stack.extend(getattr(n, "m_Children", []) or [])
    return False


for bname in sorted(os.listdir(BUNDLES)):
    try:
        env = UnityPy.load(os.path.join(BUNDLES, bname))
    except Exception:  # noqa: BLE001
        continue
    for obj in env.objects:
        if obj.type.name != "MonoBehaviour":
            continue
        st = getattr(obj, "serialized_type", None)
        node = getattr(st, "node", None) if st else None
        if node is None or not node_has(node, FIELD):
            continue
        try:
            t = obj.read_typetree()
        except Exception:  # noqa: BLE001
            continue
        key = t.get(FIELD) or ""
        boss = t.get("m_boss")
        if not key and not boss:
            continue
        go = t.get("m_GameObject") or {}
        name = "?"
        try:
            g = obj.assets_file.objects.get(go.get("m_PathID"))
            if g is not None:
                name = g.read().m_Name
        except Exception:  # noqa: BLE001
            pass
        print(f"{name:28} boss={boss} key={key!r} m_name={t.get('m_name')!r} bundle={bname}", flush=True)
