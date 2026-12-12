from pathlib import Path

root = Path(r"c:\GitHub\7D2D-Mods\02_ActiveBuild\zzzzzAGF-V3-COMPAT-DishongTowerChallenge-v1.0.1")
hud = root / "Config" / "Bundle" / "10_HUDPlus"
win_src = (hud / "XUi_InGame" / "windows.xml").read_text(encoding="utf-8")
start = win_src.find('\t\t\t\t<rect name="tabsHeader">')
end = win_src.find('\t\t\t\t<rect name="tabsContents">')
if start < 0 or end < 0:
    raise SystemExit("tab block missing %s %s" % (start, end))
win_src = win_src[:start] + win_src[end:]
floor = """
	<conditional>
		<if cond="mod_loaded('DishongTowerChallenge')">
			<append xpath="/windows/window[@name='windowCompass']">
				<rect name="floorLevel" controller="PlayerStats, EnhancedAGF" pos="70,-87" width="380">
					<label depth="6" name="TextContent" pos="0,0" font_size="60" color="[white]" justify="center" text="{PlayerFloorLevelDTC}" height="35" width="380" style="outline" effect="outline" effect_distance="1,1" effect_color="[black]"/>
				</rect>
			</append>
			<set xpath="/windows/window[@name='windowTargetBar']/rect[1]/@pos">-199,-142</set>
			<set xpath="/windows/window[@name='windowTargetBar']/rect[2]/@pos">-267,-142</set>
		</if>
	</conditional>
"""
close = "</AGF-HUDPlus>"
if close not in win_src:
    raise SystemExit("no root close")
win_src = win_src.replace(close, floor + close, 1)
(root / "Config" / "XUi_InGame" / "windows.xml").write_text(win_src, encoding="utf-8")
xui = (hud / "XUi_InGame" / "xui.xml").read_text(encoding="utf-8")
block = "\t<!-- 3. MENUS AND CHAT. THE FEATURES MENU IS ADDED TO THE PAUSE MENU. -->\n\t<append xpath=\"/xui/window_group[@name='ingameMenu']\">\n\t\t<window name=\"windowAGFFeatures\"/>\n\t</append>\n"
if block not in xui:
    raise SystemExit("xui append missing")
xui = xui.replace(block, "", 1)
(root / "Config" / "XUi_InGame" / "xui.xml").write_text(xui, encoding="utf-8")
(root / "Config" / "XUi_InGame" / "templates.xml").write_text((hud / "XUi_InGame" / "templates.xml").read_text(encoding="utf-8"), encoding="utf-8")
common = root / "Config" / "XUi_Common"
common.mkdir(exist_ok=True)
(common / "styles.xml").write_text((hud / "XUi_Common" / "styles.xml").read_text(encoding="utf-8"), encoding="utf-8")
for rel in ["XUi_InGame/windows.xml", "XUi_InGame/xui.xml", "XUi_InGame/templates.xml", "XUi_Common/styles.xml"]:
    p = hud / rel
    if p.exists():
        p.unlink()
print("tabsHeader left", "tabsHeader" in win_src)
print("feat tab left", "xuiAGFFeatTab" in win_src)
print("ingame append left", "ingameMenu" in xui)
print("floor", "floorLevel" in win_src)
