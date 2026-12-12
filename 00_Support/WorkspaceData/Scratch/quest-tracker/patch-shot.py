import base64
from pathlib import Path

art = Path(r"c:\GitHub\7D2D-Mods\00_Support\WorkspaceData\Scratch\quest-tracker\art")
hand = base64.b64encode((art / "hand.png").read_bytes()).decode()
mouse = base64.b64encode((art / "mouse.png").read_bytes()).decode()
canvas = Path(r"C:\Users\rft30\.cursor\projects\c-GitHub-7D2D-Mods\canvases\vanilla-quest-tracker.canvas.tsx")
text = canvas.read_text(encoding="utf-8")

def swap(old, new, label):
    global text
    if old not in text:
        raise SystemExit("missing " + label)
    text = text.replace(old, new, 1)

swap(
    'const PLATE = "rgba(0, 0, 0, 0.72)";\nconst WORLD = "#3e4636";',
    'const PLATE = "rgba(0, 0, 0, 0.17)";\nconst WORLD = "#4C7195";\nconst TAG = "#FFA94D";',
    "plate",
)
swap(
    'const FONT = "ReferenceFont, Arial Narrow, Arial, sans-serif";',
    'const HAND_URI = "data:image/png;base64,' + hand + '";\n'
    'const MOUSE_URI = "data:image/png;base64,' + mouse + '";\n'
    'const FONT = "ReferenceFont, Arial Narrow, Arial, sans-serif";',
    "font",
)
swap(
    """type Line = {
  text: string;
  state?: string;
  stateColor?: string;
  mark: Mark;
  markColor?: string;
};

type HintPart = { color: string; text: string };""",
    """type Bit = { color: string; text: string };

type Line = {
  text: string;
  parts?: Bit[];
  state?: string;
  stateColor?: string;
  mark: Mark;
  markColor?: string;
};

type HintPart = { color: string; text: string; img?: string };""",
    "types",
)
swap(
    """    lines: [
      { text: "Gather Plant Fibers", state: "10/10", stateColor: GREEN, mark: "none" },
      { text: "Gather Wood", state: "10/10", stateColor: GREEN, mark: "none" },
      { text: "Gather Small Stone", state: "0/5", stateColor: ORANGE, mark: "none" },
    ],
    hint: [
      [
        { color: GREEN, text: "Press " },
        { color: ORANGE, text: "( " },
        { color: RED, text: "Left Mouse" },
        { color: ORANGE, text: " ) to punch grass, shrubs, and small stones. Look for " },
        { color: YELLOW, text: "yellow " },
        { color: ORANGE, text: "navigation icons to find resources." },
      ],
    ],""",
    """    lines: [
      {
        text: "Gather Plant Fibers",
        parts: [
          { color: WHITE, text: "Gather " },
          { color: TAG, text: "[Resource]" },
          { color: WHITE, text: " Plant Fibers" },
        ],
        state: "10/10",
        stateColor: GREEN,
        mark: "none",
      },
      {
        text: "Gather Wood",
        parts: [
          { color: WHITE, text: "Gather " },
          { color: TAG, text: "[Build]" },
          { color: WHITE, text: " Wood" },
        ],
        state: "10/10",
        stateColor: GREEN,
        mark: "none",
      },
      {
        text: "Gather Small Stone",
        parts: [
          { color: WHITE, text: "Gather " },
          { color: TAG, text: "[Ore]" },
          { color: WHITE, text: " Small Stone" },
        ],
        state: "0/5",
        stateColor: ORANGE,
        mark: "none",
      },
    ],
    hint: [
      [
        { color: GREEN, text: "Press " },
        { color: ORANGE, text: "", img: MOUSE_URI },
        { color: ORANGE, text: " to punch grass, shrubs, and small stones. Look for " },
        { color: YELLOW, text: "yellow " },
        { color: ORANGE, text: "navigation icons to find resources." },
      ],
    ],""",
    "gather",
)
swap(
    """  if (sprite === "gather") {
    return (
      <svg width={32} height={32} viewBox="0 0 32 32" aria-hidden>
        <path d="M16 26c0-8 6-12 10-14-2 8-6 12-10 14z M16 26C10 18 8 12 6 8c6 2 10 8 10 18z" {...common} />
      </svg>
    );
  }""",
    """  if (sprite === "gather") {
    return <img src={HAND_URI} width={32} height={32} alt="" style={{ objectFit: "contain" }} />;
  }""",
    "hand",
)
swap(
    """                {line.text}
                {line.state ? <span style={{ color: line.stateColor }}> {line.state}</span> : null}""",
    """                {line.parts ? line.parts.map((part, p) => (
                  <span key={p} style={{ color: part.color }}>{part.text}</span>
                )) : line.text}
                {line.state ? <span style={{ color: line.stateColor }}> {line.state}</span> : null}""",
    "line",
)
swap(
    """                {row.map((part, i) => (
                  <span key={i} style={{ color: part.color }}>
                    {part.text}
                  </span>
                ))}""",
    """                {row.map((part, i) => (
                  <span key={i} style={{ color: part.color }}>
                    {part.img ? (
                      <img src={part.img} alt="" style={{ height: 18, width: "auto", verticalAlign: "-3px", textShadow: "none" }} />
                    ) : (
                      part.text
                    )}
                  </span>
                ))}""",
    "hint",
)
text = text.replace('            letterSpacing: "-0.012em",\n', "")
canvas.write_text(text, encoding="utf-8")
print("ok", canvas.stat().st_size)
