import base64
from pathlib import Path
import UnityPy
from PIL import Image

art = Path(r"c:\GitHub\7D2D-Mods\00_Support\WorkspaceData\Scratch\quest-tracker\art")
env = UnityPy.load(r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\7DaysToDie_Data\data.unity3d")
symbol = None
for obj in env.objects:
    if obj.type.name == "Texture2D" and obj.path_id == 162:
        symbol = obj.read().image
mouse = symbol.crop((515, 381, 515 + 64, 381 + 64))
mouse.save(art / "sprite-mouse-left.png")

files = {
    "POPUP_URI": art / "sprite-ui_game_popup.png",
    "QUEST_URI": art / "sprite-ui_game_symbol_quest.png",
    "TREASURE_URI": art / "sprite-ui_game_symbol_treasure.png",
    "MAP_URI": art / "sprite-ui_game_symbol_map.png",
    "GATHER_URI": art / "sprite-ui_game_symbol_challenge_basics_gather_resources.png",
    "CRAFT_URI": art / "sprite-ui_game_symbol_challenge_basics_craft_tools.png",
    "CHECK_URI": art / "sprite-ui_game_symbol_check.png",
    "MOUSE_URI": art / "sprite-mouse-left.png",
}
block = ""
for name, path in files.items():
    b64 = base64.b64encode(path.read_bytes()).decode()
    block += f'const {name} = "data:image/png;base64,{b64}";\n'
    print(name, path.stat().st_size)

canvas = Path(r"C:\Users\rft30\.cursor\projects\c-GitHub-7D2D-Mods\canvases\vanilla-quest-tracker.canvas.tsx")
lines = canvas.read_text(encoding="utf-8").splitlines(keepends=True)
out = []
for line in lines:
    if line.startswith("const HAND_URI") or line.startswith("const MOUSE_URI"):
        if line.startswith("const HAND_URI"):
            out.append(block)
        continue
    out.append(line)
text = "".join(out)

old_header = '''function HeaderMark({ sprite }: { sprite: Card["sprite"] }) {
  const common = { fill: "none" as const, stroke: WHITE, strokeWidth: 2 };
  if (sprite === "treasure") {
    return (
      <svg width={32} height={32} viewBox="0 0 32 32" aria-hidden>
        <path d="M5 13h22v13H5z M3 13h26l-3-5H6z M16 8v18" {...common} />
      </svg>
    );
  }
  if (sprite === "map") {
    return (
      <svg width={32} height={32} viewBox="0 0 32 32" aria-hidden>
        <path d="M6 8l7-2 6 2 7-2v18l-7 2-6-2-7 2z M13 6v18 M19 8v18" {...common} />
      </svg>
    );
  }
  if (sprite === "gather") {
    return <img src={HAND_URI} width={32} height={32} alt="" style={{ objectFit: "contain" }} />;
  }
  if (sprite === "craft") {
    return (
      <svg width={32} height={32} viewBox="0 0 32 32" aria-hidden>
        <path d="M7 25 L19 9 M17 7h8v8" {...common} />
      </svg>
    );
  }
  return (
    <svg width={32} height={32} viewBox="0 0 32 32" aria-hidden>
      <path d="M16 4l10 12-10 12L6 16z" {...common} />
    </svg>
  );
}'''
new_header = '''const ICONS: Record<Card["sprite"], string> = {
  quest: QUEST_URI,
  treasure: TREASURE_URI,
  map: MAP_URI,
  gather: GATHER_URI,
  craft: CRAFT_URI,
};

function HeaderMark({ sprite }: { sprite: Card["sprite"] }) {
  return <img src={ICONS[sprite]} width={32} height={32} alt="" style={{ objectFit: "contain" }} />;
}'''
if old_header not in text:
    raise SystemExit("header missing")
text = text.replace(old_header, new_header, 1)

old_row = '''function RowMark({ line }: { line: Line }) {
  if (line.mark === "none") return null;
  const color = line.markColor ?? ORANGE;
  return (
    <svg width={22} height={22} viewBox="0 0 22 22" aria-hidden style={{ position: "absolute", left: 280, top: -2 }}>
      {line.mark === "check" ? (
        <path d="M4 11l4 5 10-11" fill="none" stroke={color} strokeWidth={2.4} />
      ) : (
        <span
          style={{
            display: "block",
            width: 22,
            height: 22,
            background: color,
            WebkitMaskImage: `url(${X_URI})`,
            maskImage: `url(${X_URI})`,
            WebkitMaskSize: "contain",
            maskSize: "contain",
            WebkitMaskRepeat: "no-repeat",
            maskRepeat: "no-repeat",
            WebkitMaskPosition: "center",
            maskPosition: "center",
          }}
        />
      )}
    </svg>
  );
}'''
new_row = '''function RowMark({ line }: { line: Line }) {
  if (line.mark === "none") return null;
  const color = line.markColor ?? ORANGE;
  const uri = line.mark === "check" ? CHECK_URI : X_URI;
  return (
    <span
      style={{
        position: "absolute",
        left: 280,
        top: -2,
        display: "block",
        width: 22,
        height: 22,
        background: color,
        WebkitMaskImage: `url(${uri})`,
        maskImage: `url(${uri})`,
        WebkitMaskSize: "contain",
        maskSize: "contain",
        WebkitMaskRepeat: "no-repeat",
        maskRepeat: "no-repeat",
        WebkitMaskPosition: "center",
        maskPosition: "center",
      }}
    />
  );
}'''
if old_row not in text:
    raise SystemExit("row missing")
text = text.replace(old_row, new_row, 1)

old_plate = '<div style={{ position: "absolute", left: 126, top: 0, width: 240, height: 43, background: PLATE, borderRadius: 22 }} />'
new_plate = '<div style={{ position: "absolute", left: 126, top: 0, width: 240, height: 43, backgroundImage: `url(${POPUP_URI})`, backgroundSize: "100% 100%" }} />'
if old_plate not in text:
    raise SystemExit("header plate missing")
text = text.replace(old_plate, new_plate, 1)

old_body = '<div style={{ position: "absolute", left: 126, top: 44, width: 240, height: bodyH, background: PLATE, borderRadius: bodyH / 2 }} />'
new_body = '<div style={{ position: "absolute", left: 126, top: 44, width: 240, height: bodyH, backgroundImage: `url(${POPUP_URI})`, backgroundSize: "100% 100%" }} />'
if old_body not in text:
    raise SystemExit("body plate missing")
text = text.replace(old_body, new_body, 1)

canvas.write_text(text, encoding="utf-8")
print("wrote", canvas.stat().st_size)
