import pathlib

root = pathlib.Path(r"c:\GitHub\7D2D-Mods\00_Support\WorkspaceData\Scratch\quest-tracker\art")
font = (root / "ReferenceFont.ttf").read_bytes()
xpng = (root / "icon-x.png").read_bytes()
import base64

font_b64 = base64.b64encode(font).decode()
x_b64 = base64.b64encode(xpng).decode()
canvas = pathlib.Path(r"C:\Users\rft30\.cursor\projects\c-GitHub-7D2D-Mods\canvases\vanilla-quest-tracker.canvas.tsx")
text = canvas.read_text(encoding="utf-8")
old = 'const FONT = \'"Arial Narrow", Arial, sans-serif\';'
new = (
    'const FONT_URI = "data:font/ttf;base64,'
    + font_b64
    + '";\nconst X_URI = "data:image/png;base64,'
    + x_b64
    + '";\nconst FONT = "ReferenceFont, Arial Narrow, Arial, sans-serif";'
)
if old not in text:
    raise SystemExit("font line missing")
text = text.replace(old, new, 1)
text = text.replace("card.title.length * 13", "card.title.length * 10")
old_x = """      ) : (
        <path d=\"M5 5l12 12M17 5L5 17\" fill=\"none\" stroke={color} strokeWidth={2.4} />
      )}"""
new_x = """      ) : (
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
      )}"""
if old_x not in text:
    raise SystemExit("x path missing")
text = text.replace(old_x, new_x, 1)
old_ret = """  return (
    <Stack gap={16}"""
new_ret = """  return (
    <>
    <style>{`@font-face{font-family:ReferenceFont;src:url(${FONT_URI}) format("truetype");}`}</style>
    <Stack gap={16}"""
if old_ret not in text:
    raise SystemExit("return missing")
text = text.replace(old_ret, new_ret, 1)
old_end = """    </Stack>
  );
}"""
new_end = """    </Stack>
    </>
  );
}"""
if old_end not in text:
    raise SystemExit("end missing")
text = text.replace(old_end, new_end, 1)
canvas.write_text(text, encoding="utf-8")
print("wrote", canvas.stat().st_size)
