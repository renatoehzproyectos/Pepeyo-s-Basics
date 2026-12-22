"""Extrae sprites y sonidos de un mod compilado y los convierte en un mod de Pepeyo's."""
import io, json, os, re, sys, zipfile
import UnityPy

mod_dir, repo = sys.argv[1], sys.argv[2]
MAX_FILE, MAX_ZIP, MAX_ENTRIES, MAX_SIDE = 6 << 20, 24 << 20, 400, 1024

# Nombres que existen en Pepeyo's (archivos y sprites recortados)
names = set()
for root, _, files in os.walk(os.path.join(repo, "Assets")):
    for f in files:
        stem, ext = os.path.splitext(f)
        if ext.lower() in (".png", ".wav", ".ogg", ".mp3", ".aif"):
            names.add(stem)
        elif ext == ".meta":
            with open(os.path.join(root, f), errors="ignore") as h:
                names.update(re.findall(r"^\s+name: (.+?)\s*$", h.read(), re.M))

found, skipped, unmatched = {}, [], set()
env = UnityPy.load(mod_dir)
for obj in env.objects:
    kind = obj.type.name
    if kind not in ("Sprite", "AudioClip"):
        continue
    try:
        d = obj.read()
        name = d.m_Name
        if name not in names:
            unmatched.add(f"{kind}: {name}")
            continue
        if kind == "Sprite":
            img = d.image
            if max(img.size) > MAX_SIDE:
                skipped.append(f"{name}: imagen demasiado grande")
                continue
            buf = io.BytesIO()
            img.save(buf, "PNG")
            data = buf.getvalue()
        else:
            data = next(iter(d.samples.values()))
        if len(data) > MAX_FILE:
            skipped.append(f"{name}: archivo demasiado grande")
            continue
        found[(kind, name)] = data
    except Exception as e:
        skipped.append(f"{kind} {obj.path_id}: {e}")

# Reparte en varios zips si supera los límites
parts, size = [[]], 0
for key, data in sorted(found.items()):
    if size + len(data) > MAX_ZIP - (1 << 20) or len(parts[-1]) >= MAX_ENTRIES - 1:
        parts.append([])
        size = 0
    parts[-1].append((key, data))
    size += len(data)

os.makedirs("converted", exist_ok=True)
for i, part in enumerate((p for p in parts if p), 1):
    sprites, sounds = [], []
    with zipfile.ZipFile(f"converted/mod_parte{i}.zip", "w", zipfile.ZIP_DEFLATED) as z:
        for n, ((kind, name), data) in enumerate(part):
            is_img = kind == "Sprite"
            path = f"{'sprites' if is_img else 'sounds'}/{n}.{'png' if is_img else 'wav'}"
            z.writestr(path, data)
            (sprites if is_img else sounds).append({"target": name, "file": path})
        z.writestr("mod.json", json.dumps({
            "formatVersion": 2, "id": f"convertido_{i}", "name": f"Mod convertido {i}",
            "version": "1.0.0", "spriteOverrides": sprites, "soundOverrides": sounds}))

with open("informe.txt", "w") as h:
    h.write(f"Convertidos: {len(found)}\n\nOMITIDOS:\n" + "\n".join(skipped)
            + "\n\nSIN EQUIVALENTE EN PEPEYO'S:\n" + "\n".join(sorted(unmatched)))
if not found:
    sys.exit("No se encontro ningun sprite o sonido con el mismo nombre.")
