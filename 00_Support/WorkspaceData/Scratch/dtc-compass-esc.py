from pathlib import Path

path = Path(r"c:\GitHub\7D2D-Mods\02_ActiveBuild\zzzzzAGF-V3-COMPAT-DishongTowerChallenge-v1.0.1\Config\XUi_InGame\windows.xml")
text = path.read_text(encoding="utf-8")

compass = r'''
			<remove xpath="/windows/window[@name='windowCompass']/rect[@name='dayTimeTemp']/label[6]"/>
			<remove xpath="/windows/window[@name='windowCompass']/rect[@name='dayTimeTemp']/label[5]"/>
			<remove xpath="/windows/window[@name='windowCompass']/rect[@name='dayTimeTemp']/conditional"/>
			<set xpath="/windows/window[@name='windowCompass']/rect[@name='dayTimeTemp']/sprite[1]/@height">76</set>
			<set xpath="/windows/window[@name='windowCompass']/rect[@name='dayTimeTemp']/label[1]/@pos">107,-14</set>
			<set xpath="/windows/window[@name='windowCompass']/rect[@name='dayTimeTemp']/label[1]/@height">38</set>
			<set xpath="/windows/window[@name='windowCompass']/rect[@name='dayTimeTemp']/label[1]/@width">80</set>
			<set xpath="/windows/window[@name='windowCompass']/rect[@name='dayTimeTemp']/label[1]/@font_size">26</set>
			<set xpath="/windows/window[@name='windowCompass']/rect[@name='dayTimeTemp']/label[2]/@pos">107,-48</set>
			<set xpath="/windows/window[@name='windowCompass']/rect[@name='dayTimeTemp']/label[2]/@height">38</set>
			<set xpath="/windows/window[@name='windowCompass']/rect[@name='dayTimeTemp']/label[2]/@width">80</set>
			<set xpath="/windows/window[@name='windowCompass']/rect[@name='dayTimeTemp']/label[2]/@font_size">26</set>
			<set xpath="/windows/window[@name='windowCompass']/rect[@name='dayTimeTemp']/label[3]/@pos">187,-14</set>
			<set xpath="/windows/window[@name='windowCompass']/rect[@name='dayTimeTemp']/label[3]/@height">38</set>
			<set xpath="/windows/window[@name='windowCompass']/rect[@name='dayTimeTemp']/label[3]/@width">125</set>
			<set xpath="/windows/window[@name='windowCompass']/rect[@name='dayTimeTemp']/label[3]/@font_size">26</set>
			<set xpath="/windows/window[@name='windowCompass']/rect[@name='dayTimeTemp']/label[4]/@pos">187,-48</set>
			<set xpath="/windows/window[@name='windowCompass']/rect[@name='dayTimeTemp']/label[4]/@height">38</set>
			<set xpath="/windows/window[@name='windowCompass']/rect[@name='dayTimeTemp']/label[4]/@width">125</set>
			<set xpath="/windows/window[@name='windowCompass']/rect[@name='dayTimeTemp']/label[4]/@font_size">26</set>
			<append xpath="/windows/window[@name='windowCompass']/rect[@name='dayTimeTemp']">
				<rect name="nightDay" controller="PlayerStats, EnhancedAGF" pos="14,-9">
					<sprite depth="8" name="Night" color="210,235,52" sprite="ui_game_symbol_twitch_special" width="40" height="40" visible="{PlayerIsNight}" tooltip_key="goZMNight"/>
					<sprite depth="8" name="Day" pos="0,-2" color="230,138,18" sprite="ui_game_symbol_hot" width="40" height="40" visible="{PlayerIsDay}" tooltip_key="goZMDay"/>
				</rect>
			</append>
			<remove xpath="/windows/window[@name='windowCompass']/rect[@name='Location']/sprite"/>
			<remove xpath="/windows/window[@name='windowCompass']/rect[@name='Location']/label"/>
			<remove xpath="/windows/window[@name='windowCompass']/rect[@name='Location']/grid"/>
			<append xpath="/windows/window[@name='windowCompass']/rect[@name='Location']">
				<rect name="statsExtra1" controller="PlayerStats, EnhancedAGF" pos="0,6" width="250" height="76" pivot="center">
					<sprite depth="2" name="background" color="0,0,0,210" type="sliced" sprite="ui_game_header_fill" foregroundlayer="true"/>
					<sprite depth="2" name="coldIcon" pos="18,-18" width="19" height="19" pivot="center" justify="center" sprite="ui_game_symbol_cold" color="201, 201, 201" foregroundlayer="true" tooltip_key="statHypothermalResist"/>
					<label depth="15" name="coldResist" pos="48,-21" width="56" height="20" pivot="center" justify="center" text="[00ffff]{PlayerColdResist}" font_size="18" tooltip_key="statHypothermalResist"/>
					<sprite depth="2" name="tempIcon" pos="106,-18" width="19" height="19" pivot="center" justify="center" sprite="ui_game_symbol_temperature" color="201, 201, 201" foregroundlayer="true" tooltip_key="xuiBuffStatCoreTemp"/>
					<label depth="15" name="coreTemp" pos="136,-21" width="56" height="20" pivot="center" justify="center" text="[DECEA3]{PlayerCoreTemp}" font_size="18" tooltip_key="xuiBuffStatCoreTemp"/>
					<sprite depth="2" name="hotIcon" pos="190,-15" width="19" height="19" pivot="center" justify="center" sprite="ui_game_symbol_hot" color="201, 201, 201" foregroundlayer="true" tooltip_key="statHyperthermalResist"/>
					<label depth="15" name="hotResist" pos="222,-21" width="56" height="20" pivot="center" justify="center" text="[ff8000]{PlayerHeatResist}" font_size="18" tooltip_key="statHyperthermalResist"/>
				</rect>
			</append>
			<set xpath="/windows/window[@name='windowCompass']//rect[@name='extraStats2']/@pos">0,-36</set>
			<remove xpath="/windows/window[@name='windowCompass']//rect[@name='extraStats2']/sprite[@name='background']"/>
			<set xpath="/windows/window[@name='windowCompass']//rect[@name='extraStats2']/sprite[@name='elevationIcon']/@pos">18,-15</set>
			<set xpath="/windows/window[@name='windowCompass']//rect[@name='extraStats2']/sprite[@name='elevationIcon']/@depth">10</set>
			<set xpath="/windows/window[@name='windowCompass']//rect[@name='extraStats2']/label[@name='elevation']/@pos">48,-17</set>
			<set xpath="/windows/window[@name='windowCompass']//rect[@name='extraStats2']/sprite[@name='lootStageIcon']/@depth">10</set>
			<set xpath="/windows/window[@name='windowCompass']//rect[@name='extraStats2']/sprite[@name='inventorySlotsIcon']/@depth">10</set>
			<set xpath="/windows/window[@name='windowCompass']//rect[@name='extraStats2']/sprite[@name='inventorySlotsIcon']/@pos">190,-15</set>
			<set xpath="/windows/window[@name='windowCompass']//rect[@name='extraStats2']/label[@name='inventorySlots']/@pos">222,-17</set>
'''
anchor = "<set xpath=\"/windows/window[@name='windowTargetBar']/rect[2]/@pos\">-267,-142</set>"
at = text.find(anchor)
if at < 0:
    raise SystemExit("floor anchor missing")
at = text.find("\n", at) + 1
text = text[:at] + compass + text[at:]


def drop_named_rect(src, name):
    token = '<rect name="%s"' % name
    count = 0
    while True:
        start = src.find(token)
        if start < 0:
            break
        i = start
        depth = 0
        while i < len(src):
            nxt_open = src.find("<rect", i)
            nxt_close = src.find("</rect>", i)
            if nxt_close < 0:
                raise SystemExit("unclosed " + name)
            if nxt_open != -1 and nxt_open < nxt_close:
                depth += 1
                i = nxt_open + 5
            else:
                depth -= 1
                i = nxt_close + len("</rect>")
                if depth == 0:
                    end = i
                    if src[end:end + 1] == "\n":
                        end += 1
                    if src[end:end + 1] == "\n":
                        end += 1
                    src = src[:start] + src[end:]
                    count += 1
                    break
    if count != 2:
        raise SystemExit("%s removed %s" % (name, count))
    return src


text = drop_named_rect(text, "options")
text = drop_named_rect(text, "links")


def rail(border, bg, selected):
    return """<sprite name="page_tabs_railFill" depth="3" pos="24,-92" sprite="ui_game_header_fill" color="%s" width="186" height="590" type="sliced" fillcenter="true"/>
                                 <sprite name="page_tabs_railBorder" depth="4" pos="24,-92" sprite="menu_empty2px" color="%s" width="186" height="590" type="sliced" fillcenter="false"/>
                                 <grid name="tabButtons" pos="32,-136" depth="12" rows="8" cols="1" cell_width="170" cell_height="46" repeat_content="true" arrangement="horizontal">
                                    <rect controller="TabSelectorButton">
                                       <simplebutton name="tabButton" depth="12" pos="0,0" width="170" height="36" font_size="22" sprite="ui_game_header_fill" bordercolor="%s" defaultcolor="%s" selectedsprite="menu_empty" selectedcolor="%s" foregroundlayer="false" caption="{tab_name_localized}"/>
                                    </rect>
                                 </grid>""" % (bg, border, border, bg, selected)


def replace_grid(src, border, bg, selected):
    start = src.find('<grid name="tabButtons" pos="357,-20"')
    if start < 0:
        raise SystemExit("tab grid missing")
    end = src.find("</grid>", start) + len("</grid>")
    return src[:start] + rail(border, bg, selected) + src[end:]


text = replace_grid(text, "[pageTabButtonBorderColor]", "[pageTabButtonBackgroundColor]", "[pageTabButtonSelectedColor]")
text = replace_grid(text, "[pageTabButtonBorderColorHV]", "[pageTabButtonBackgroundColorHV]", "[pageTabButtonSelectedColorHV]")


def discord(caption_colors):
    border, bg, hover, selected, caption = caption_colors
    return """<rect name="headerDiscord" controller="NewsWindow" sources="@modfolder:Links/discord.xml" pos="914,-45" width="170" height="36" disableautobackground="true">
                           <simplebutton name="btnLink" width="170" height="36" font_size="22" sprite="ui_game_header_fill" bordercolor="%s" defaultcolor="%s" hovercolor="%s" selectedsprite="menu_empty" selectedcolor="%s" foregroundlayer="false" caption_key="%s" enabled="{has_link}" gamepad_selectable="{has_news}"/>
                        </rect>
""" % (border, bg, hover, selected, caption)


def insert_discord(src, motto_key, colors):
    idx = src.find(motto_key)
    if idx < 0:
        raise SystemExit("motto missing " + motto_key)
    close = src.find("</rect>", idx)
    return src[:close] + discord(colors) + src[close:]


text = insert_discord(
    text,
    "windowESC_color_header_motto",
    ("[linkButtonBorderColor]", "[linkButtonBackgroundColor]", "[linkButtonHoverColor]", "[pageTabButtonSelectedColor]", "windowESC_color_link_1_label"),
)
text = insert_discord(
    text,
    "windowESC_highvisibility_header_motto",
    ("[linkButtonBorderColorHV]", "[linkButtonBackgroundColorHV]", "[linkButtonHoverColorHV]", "[pageTabButtonSelectedColorHV]", "windowESC_highvisibility_link_1_label"),
)


def ui_page(suffix, title_color, body_color, border, bg, selected):
    name = "page_ui" + suffix
    return """
                              <rect name="%s" controller="TabSelectorTab" tab_key="xuiAGFFeatTabHUD">
                                 <label name="%s_title" depth="10" pos="550,-40" width="1100" height="80" pivot="center" justify="center" effect="Outline8" effect_color="0,0,0,255" effect_distance="1,1" color="%s" font_size="36" text_key="xuiAGFFeatTabHUD" foregroundlayer="true"/>
                                 <rect name="%s_opacity" controller="EnhancedMenuBackgroundOpacity, EnhancedAGF" pos="229,-120" width="414" height="120" disableautobackground="true">
                                    <label name="%s_opacityTitle" depth="12" pos="8,-8" width="398" height="24" justify="center" pivot="topleft" overflow="shrinkcontent" effect="Outline8" effect_color="0,0,0,255" effect_distance="1,1" foregroundlayer="true" color="%s" font_size="22" text_key="xuiAGFFeatMenuBgOpacityWord"/>
                                    <simplebutton name="btnMenuOpacityDefault" pos="8,-40" depth="12" width="96" height="36" font_size="22" sprite="ui_game_header_fill" bordercolor="%s" defaultcolor="%s" selectedsprite="menu_empty" selectedcolor="%s" selected="{menu_opacity_default_selected}" caption_key="xuiAGFFeatMenuBgOpacityDefault" gamepad_selectable="false" foregroundlayer="false" on_press="true"/>
                                    <simplebutton name="btnMenuOpacityMedium" pos="112,-40" depth="12" width="96" height="36" font_size="22" sprite="ui_game_header_fill" bordercolor="%s" defaultcolor="%s" selectedsprite="menu_empty" selectedcolor="%s" selected="{menu_opacity_medium_selected}" caption_key="xuiAGFFeatMenuBgOpacityMedium" gamepad_selectable="false" foregroundlayer="false" on_press="true"/>
                                    <simplebutton name="btnMenuOpacityHigh" pos="216,-40" depth="12" width="96" height="36" font_size="22" sprite="ui_game_header_fill" bordercolor="%s" defaultcolor="%s" selectedsprite="menu_empty" selectedcolor="%s" selected="{menu_opacity_high_selected}" caption_key="xuiAGFFeatMenuBgOpacityHigh" gamepad_selectable="false" foregroundlayer="false" on_press="true"/>
                                    <simplebutton name="btnMenuOpacityFull" pos="320,-40" depth="12" width="84" height="36" font_size="22" sprite="ui_game_header_fill" bordercolor="%s" defaultcolor="%s" selectedsprite="menu_empty" selectedcolor="%s" selected="{menu_opacity_full_selected}" caption_key="xuiAGFFeatBtnFull" gamepad_selectable="false" foregroundlayer="false" on_press="true"/>
                                 </rect>
                              </rect>
""" % (name, name, title_color, name, name, body_color, border, bg, selected, border, bg, selected, border, bg, selected, border, bg, selected)


def insert_page(src, body_key, page_xml):
    idx = src.find(body_key)
    if idx < 0:
        raise SystemExit("page body missing " + body_key)
    close = src.find("</rect>", idx)
    at = src.find("\n", close) + 1
    return src[:at] + page_xml + src[at:]


text = insert_page(
    text,
    "windowESC_color_page_3_body",
    ui_page("", "[pageTitleColor]", "[pageBodyColor]", "[pageTabButtonBorderColor]", "[pageTabButtonBackgroundColor]", "[pageTabButtonSelectedColor]"),
)
text = insert_page(
    text,
    "windowESC_highvisibility_page_3_body",
    ui_page("_hv", "[pageTitleColorHV]", "[pageBodyColorHV]", "[pageTabButtonBorderColorHV]", "[pageTabButtonBackgroundColorHV]", "[pageTabButtonSelectedColorHV]"),
)

replacements = {
    'name="page_1_title" depth="10" pos="0,-82" justify="center"': 'name="page_1_title" depth="10" pos="550,-40" width="1100" height="80" pivot="center" justify="center"',
    'name="page_2_title" depth="10" pos="0,-82" justify="center"': 'name="page_2_title" depth="10" pos="550,-40" width="1100" height="80" pivot="center" justify="center"',
    'name="page_3_title" depth="10" pos="0,-82" justify="center"': 'name="page_3_title" depth="10" pos="550,-40" width="1100" height="80" pivot="center" justify="center"',
    'name="page_1_hv_title" depth="10" pos="0,-82" justify="center"': 'name="page_1_hv_title" depth="10" pos="550,-40" width="1100" height="80" pivot="center" justify="center"',
    'name="page_2_hv_title" depth="10" pos="0,-82" justify="center"': 'name="page_2_hv_title" depth="10" pos="550,-40" width="1100" height="80" pivot="center" justify="center"',
    'name="page_3_hv_title" depth="10" pos="0,-82" justify="center"': 'name="page_3_hv_title" depth="10" pos="550,-40" width="1100" height="80" pivot="center" justify="center"',
    'pos="26,-144" width="512"': 'pos="229,-120" width="400"',
    'pos="562,-144" width="512"': 'pos="649,-120" width="400"',
    'pos="26,-144" width="1048"': 'pos="229,-120" width="820"',
}
for old, new in replacements.items():
    found = text.count(old)
    if found == 0:
        raise SystemExit("missing " + old)
    text = text.replace(old, new)

path.write_text(text, encoding="utf-8")
print("compass", "statsExtra1" in text)
print("options left", '<rect name="options"' in text)
print("links left", '<rect name="links"' in text)
print("ui pages", text.count('tab_key="xuiAGFFeatTabHUD"'))
print("discord", text.count("headerDiscord"))
