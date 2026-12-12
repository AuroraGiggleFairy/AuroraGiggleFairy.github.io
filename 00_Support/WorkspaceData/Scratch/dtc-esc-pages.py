from pathlib import Path

path = Path(r"c:\GitHub\7D2D-Mods\02_ActiveBuild\zzzzzAGF-V3-COMPAT-DishongTowerChallenge-v1.0.1\Config\XUi_InGame\windows.xml")
text = path.read_text(encoding="utf-8")

old_win = '<window name="windowESC" depth="10" width="1240" height="1080" anchor="CenterCenter" cursor_area="true">'
new_win = '<window name="windowESC" depth="10" pos="0,0" width="1920" height="1080" anchor="CenterCenter" cursor_area="true">'
if old_win not in text:
    raise SystemExit("window tag missing")
text = text.replace(old_win, new_win, 1)


def slice_rect(src, name):
    token = '<rect name="%s"' % name
    start = src.find(token)
    if start < 0:
        raise SystemExit("missing " + name)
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
                return start, i
    raise SystemExit("no end " + name)


def replace_rect(src, name, new_xml):
    start, end = slice_rect(src, name)
    if src[end:end + 1] == "\n":
        end += 1
    return src[:start] + new_xml + src[end:]


hud_start, hud_end = slice_rect(text, "page_hud_hv")
hud = text[hud_start:hud_end]


def ui_copy(prefix):
    block = hud.replace("page_hud_hv", prefix)
    block = block.replace('name="%s"' % prefix, 'name="%s"' % prefix, 1)
    return block + "\n"


def text_page(name, tab_key, title_key, body_key, title_color, body_color, fill, border):
    return """<rect name="%s" controller="TabSelectorTab" tab_key="%s">
                                 <label name="%s_title" depth="10" pos="550,-40" width="1100" height="80" pivot="center" justify="center" effect="Outline8" effect_color="0,0,0,255" effect_distance="1,1" color="%s" font_size="36" text_key="%s" foregroundlayer="true"/>
                                 <rect name="%s_box" pos="217,-80" width="871" height="614" disableautobackground="true">
                                    <sprite name="%s_fill" depth="3" pos="12,-12" width="847" height="590" sprite="ui_game_header_fill" color="%s" type="sliced" fillcenter="true"/>
                                    <sprite name="%s_border" depth="4" pos="12,-12" width="847" height="590" sprite="menu_empty2px" color="%s" type="sliced" fillcenter="false"/>
                                    <label name="%s_body" depth="10" pos="28,-28" width="815" height="558" justify="left" pivot="topleft" overflow="clampcontent" effect="Outline8" effect_color="0,0,0,255" effect_distance="1,1" color="%s" font_size="24" text_key="%s" foregroundlayer="true"/>
                                 </rect>
                              </rect>
""" % (name, tab_key, name, title_color, title_key, name, name, fill, name, border, name, body_color, body_key)


color_pages = {
    "page_1": text_page("page_0", "windowESC_color_page_0_button", "windowESC_color_page_0_title", "windowESC_color_page_0_body", "[pageTitleColor]", "[pageBodyColor]", "[pageTabButtonBackgroundColor]", "[panelBorderColor]")
    + text_page("page_1", "windowESC_color_page_1_button", "windowESC_color_page_1_button", "windowESC_color_page_1_rules", "[pageTitleColor]", "[pageBodyColor]", "[pageTabButtonBackgroundColor]", "[panelBorderColor]"),
    "page_2": text_page("page_2", "windowESC_color_page_2_button", "windowESC_color_page_2_title", "windowESC_color_page_2_body", "[pageTitleColor]", "[pageBodyColor]", "[pageTabButtonBackgroundColor]", "[panelBorderColor]"),
    "page_3": text_page("page_3", "windowESC_color_page_3_button", "windowESC_color_page_3_title", "windowESC_color_page_3_body", "[pageTitleColor]", "[pageBodyColor]", "[pageTabButtonBackgroundColor]", "[panelBorderColor]"),
    "page_ui": ui_copy("escUi"),
}
# page_1 replacement includes welcome before it, so do page_1 first while the name still exists
text = replace_rect(text, "page_1", color_pages["page_1"])
text = replace_rect(text, "page_2", color_pages["page_2"])
text = replace_rect(text, "page_3", color_pages["page_3"])
text = replace_rect(text, "page_ui", color_pages["page_ui"])

hv_pages = {
    "page_1_hv": text_page("page_0_hv", "windowESC_highvisibility_page_0_button", "windowESC_highvisibility_page_0_title", "windowESC_highvisibility_page_0_body", "[pageTitleColorHV]", "[pageBodyColorHV]", "[pageTabButtonBackgroundColorHV]", "[panelBorderColorHV]")
    + text_page("page_1_hv", "windowESC_highvisibility_page_1_button", "windowESC_highvisibility_page_1_button", "windowESC_highvisibility_page_1_rules", "[pageTitleColorHV]", "[pageBodyColorHV]", "[pageTabButtonBackgroundColorHV]", "[panelBorderColorHV]"),
    "page_2_hv": text_page("page_2_hv", "windowESC_highvisibility_page_2_button", "windowESC_highvisibility_page_2_title", "windowESC_highvisibility_page_2_body", "[pageTitleColorHV]", "[pageBodyColorHV]", "[pageTabButtonBackgroundColorHV]", "[panelBorderColorHV]"),
    "page_3_hv": text_page("page_3_hv", "windowESC_highvisibility_page_3_button", "windowESC_highvisibility_page_3_title", "windowESC_highvisibility_page_3_body", "[pageTitleColorHV]", "[pageBodyColorHV]", "[pageTabButtonBackgroundColorHV]", "[panelBorderColorHV]"),
    "page_ui_hv": ui_copy("escUiHv"),
}
text = replace_rect(text, "page_1_hv", hv_pages["page_1_hv"])
text = replace_rect(text, "page_2_hv", hv_pages["page_2_hv"])
text = replace_rect(text, "page_3_hv", hv_pages["page_3_hv"])
text = replace_rect(text, "page_ui_hv", hv_pages["page_ui_hv"])

path.write_text(text, encoding="utf-8")
print("window", 'width="1920"' in text[text.find("windowESC"):text.find("windowESC") + 120])
print("welcome", text.count('tab_key="windowESC_color_page_0_button"'))
print("rules box", "windowESC_color_page_1_rules" in text)
print("ui boxes", "escUi_menuBg" in text and "escUiHv_menuBg" in text)
