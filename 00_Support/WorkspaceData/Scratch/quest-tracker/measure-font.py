from PIL import Image, ImageDraw, ImageFont

font = ImageFont.truetype(
    r"c:\GitHub\7D2D-Mods\00_Support\WorkspaceData\Scratch\quest-tracker\art\ReferenceFont.ttf",
    26,
)
lines = [
    "Gather [Resource] Plant Fibers 10/10",
    "Gather [Build] Wood 10/10",
    "Gather [Ore] Small Stone 0/5",
    "GATHER RESOURCES",
]
for s in lines:
    b = font.getbbox(s)
    print(b[2] - b[0], s)
