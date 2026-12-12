from pathlib import Path

path = Path(r"c:\GitHub\7D2D-Mods\02_ActiveBuild\zzzzzAGF-V3-COMPAT-DishongTowerChallenge-v1.0.1\Config\XUi_InGame\windows.xml")
text = path.read_text(encoding="utf-8")

marker = "mod_loaded('AGF-COMPAT-DishongTowerChallenge')"
idx = text.find(marker)
start = text.rfind("<conditional>", 0, idx)
depth = 0
i = start
end = None
while i < len(text):
    open_at = text.find("<conditional>", i)
    close_at = text.find("</conditional>", i)
    if close_at < 0:
        raise SystemExit("no close")
    if open_at != -1 and open_at < close_at:
        depth += 1
        i = open_at + len("<conditional>")
    else:
        depth -= 1
        i = close_at + len("</conditional>")
        if depth == 0:
            end = i
            break
if end is None:
    raise SystemExit("unbalanced")
if not text[end:].startswith("\n"):
    raise SystemExit("expected newline")
end = text.find("\n", end) + 1

new_block = """<conditional>
						<if cond="mod_loaded('AGF-COMPAT-DishongTowerChallenge')">
							<conditional>
								<if cond="mod_loaded('AGF-AutoRun')">
									<sprite depth="12" name="sprint" atlas="{uiatlas}" sprite="server_z_always_run" size="36,36" pos="176,-18" pivot="left" foregroundlayer="true" visible="{# sprintactive and (autorunMountedVisible != 'true' or VehicleUsesPlayerStamina == 'true') and (PlayerBmKillOn != 'true' or (PlayerKillHudPlayerVisible != 'true' and PlayerKillHudZombieVisible != 'true' and PlayerKillHudDeathVisible != 'true')) #}"/>
									<sprite depth="12" name="sprintRaised" atlas="{uiatlas}" sprite="server_z_always_run" size="36,36" pos="176,22" pivot="left" foregroundlayer="true" visible="{# sprintactive and (autorunMountedVisible != 'true' or VehicleUsesPlayerStamina == 'true') and PlayerBmKillOn == 'true' and (PlayerKillHudPlayerVisible == 'true' or PlayerKillHudZombieVisible == 'true' or PlayerKillHudDeathVisible == 'true') #}"/>
									<sprite depth="12" name="autorun" atlas="{uiatlas}" sprite="ui_game_symbol_drive" size="36,36" pos="220,-18" pivot="left" foregroundlayer="true" visible="{# autorunOnFootVisible == 'true' and (PlayerBmKillOn != 'true' or (PlayerKillHudPlayerVisible != 'true' and PlayerKillHudZombieVisible != 'true' and PlayerKillHudDeathVisible != 'true')) #}"/>
									<sprite depth="12" name="autorunRaised" atlas="{uiatlas}" sprite="ui_game_symbol_drive" size="36,36" pos="220,22" pivot="left" foregroundlayer="true" visible="{# autorunOnFootVisible == 'true' and PlayerBmKillOn == 'true' and (PlayerKillHudPlayerVisible == 'true' or PlayerKillHudZombieVisible == 'true' or PlayerKillHudDeathVisible == 'true') #}"/>
								</if>
								<else>
									<sprite depth="12" name="sprint" atlas="{uiatlas}" sprite="server_z_always_run" size="36,36" pos="176,-18" pivot="left" foregroundlayer="true" visible="{# sprintactive and (PlayerBmKillOn != 'true' or (PlayerKillHudPlayerVisible != 'true' and PlayerKillHudZombieVisible != 'true' and PlayerKillHudDeathVisible != 'true')) #}"/>
									<sprite depth="12" name="sprintRaised" atlas="{uiatlas}" sprite="server_z_always_run" size="36,36" pos="176,22" pivot="left" foregroundlayer="true" visible="{# sprintactive and PlayerBmKillOn == 'true' and (PlayerKillHudPlayerVisible == 'true' or PlayerKillHudZombieVisible == 'true' or PlayerKillHudDeathVisible == 'true') #}"/>
								</else>
							</conditional>
						</if>
						<else>
							<conditional>
								<if cond="mod_loaded('AGF-AutoRun')">
									<sprite depth="12" name="sprint" atlas="{uiatlas}" sprite="server_z_always_run" size="36,36" pos="176,-18" pivot="left" foregroundlayer="true" visible="{# sprintactive and autorunMountedVisible != 'true' #}"/>
									<sprite depth="12" name="autorun" atlas="{uiatlas}" sprite="ui_game_symbol_drive" size="36,36" pos="220,-18" pivot="left" foregroundlayer="true" visible="{autorunOnFootVisible}"/>
								</if>
								<else>
									<sprite depth="12" name="sprint" atlas="{uiatlas}" sprite="server_z_always_run" size="36,36" pos="176,-18" pivot="left" foregroundlayer="true" visible="{sprintactive}"/>
								</else>
							</conditional>
						</else>
					</conditional>
"""
text = text[:start] + new_block + text[end:]

turbo_start = text.find('\t\t\t\t<rect name="vehicleTurboLane"')
cruise_end_marker = '\t\t\t\t<rect name="vehicleAuxPanelAGF" visible="false"/>'
turbo_end = text.find(cruise_end_marker)
if turbo_start < 0 or turbo_end < 0 or turbo_end < turbo_start:
    raise SystemExit("turbo block missing %s %s" % (turbo_start, turbo_end))
turbo = text[turbo_start:turbo_end]
indented = "\n".join(("\t" + line) if line.strip() else line for line in turbo.split("\n"))
wrapped = (
    "\t\t\t\t<conditional>\n"
    "\t\t\t\t\t<if cond=\"mod_loaded('AGF-AutoRun')\">\n"
    + indented
    + "\t\t\t\t\t</if>\n"
    "\t\t\t\t</conditional>\n"
)
text = text[:turbo_start] + wrapped + text[turbo_end:]
path.write_text(text, encoding="utf-8")
print("sprint ungated", "autorunMountedVisible != 'true' or VehicleUsesPlayerStamina" in text[text.find("name=\"sprint\""):text.find("name=\"sprint\"")+2500])
print("autorun gate", text.count("mod_loaded('AGF-AutoRun')"))
print("turbo gated", "mod_loaded('AGF-AutoRun')" in text[text.find("vehicleTurboLane")-200:text.find("vehicleTurboLane")])
