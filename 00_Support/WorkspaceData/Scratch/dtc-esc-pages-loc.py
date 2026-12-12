from pathlib import Path

dest = Path(r"c:\GitHub\7D2D-Mods\02_ActiveBuild\zzzzzAGF-V3-COMPAT-DishongTowerChallenge-v1.0.1\Config\Localization.csv")
welcome = (
    "Welcome to the Dishong Tower Challenge.\\n\\n"
    "Fight your way to the top of the tower, loot and craft what you need, then escape by gyrocopter.\\n\\n"
    "Failure is not an option.\\n\\n"
    "You have [C26700]ONE[-] life. Make it count."
)
rules = (
    "[EDE100]1:[-] Keep [C26700]DEFAULT[-] player block damage, zombie block damage, XP gain, and similar settings. "
    "Loot should be [C26700]no higher[-] than [C26700]100%[-].\\n\\n"
    "[EDE100]2:[-] You may set loot [C26700]LOWER[-] than [C26700]100%[-].\\n"
    "Enemy block damage may be [C26700]HIGHER[-] than [C26700]100%[-].\\n"
    "Player block damage may be [C26700]LOWER[-] than [C26700]100%[-].\\n\\n"
    "[EDE100]3:[-] You [C26700]must[-] enter Dishong Tower immediately and [C26700]cannot leave[-] after that.\\n\\n"
    "[EDE100]4:[-] Rubble around the tower is [C26700]NOT[-] part of the tower.\\n"
    "Do [C26700]NOT[-] use it to support builds or crops unless done [C26700]WITHOUT[-] touching it.\\n\\n"
    "[EDE100]5:[-] Bridges off the building are allowed, but they must be self-supporting and [C26700]cannot touch the ground[-].\\n\\n"
    "[EDE100]6:[-] You may [C26700]not[-] mine or dig under the building.\\n\\n"
    "[EDE100]7:[-] If you die, [C26700]GAME OVER[-].\\n\\n"
    "[EDE100]8:[-] Survive until you can craft a gyrocopter and fly to trader safety."
)
rows = [
    'windowESC_color_page_0_button,,UI,,,,"[FFFFFF]Welcome[-]"',
    'windowESC_color_page_0_title,,UI,,,,"Welcome"',
    'windowESC_color_page_0_body,,UI,,,,"%s"' % welcome,
    'windowESC_color_page_1_rules,,UI,,,,"%s"' % rules,
    'windowESC_highvisibility_page_0_button,,UI,,,,"[FFFFFF]Welcome[-]"',
    'windowESC_highvisibility_page_0_title,,UI,,,,"Welcome"',
    'windowESC_highvisibility_page_0_body,,UI,,,,"%s"' % welcome,
    'windowESC_highvisibility_page_1_rules,,UI,,,,"%s"' % rules,
]
text = dest.read_text(encoding="utf-8-sig")
if not text.endswith("\n"):
    text += "\n"
for row in rows:
    key = row.split(",", 1)[0]
    if key not in text:
        text += row + "\n"
dest.write_text(text, encoding="utf-8")
print("welcome key", "windowESC_color_page_0_button" in text)
