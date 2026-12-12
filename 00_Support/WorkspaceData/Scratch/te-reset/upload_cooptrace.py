import base64
import hashlib
import xml.etree.ElementTree as ET
from pathlib import Path
import paramiko

local = Path(r"c:\GitHub\7D2D-Mods\00_DLL-Projects\Projects\DLL_CoopTrace\bin\CoopTrace.dll")
tree = ET.parse(r"C:\Users\rft30\AppData\Roaming\FileZilla\sitemanager.xml")
password = None
for server in tree.iter("Server"):
    name = server.findtext("Name") or ""
    if name == "Giggles Site":
        password = base64.b64decode(server.findtext("Pass") or "").decode("utf-8")
        break
if not password:
    raise SystemExit("site missing")

client = paramiko.SSHClient()
client.set_missing_host_key_policy(paramiko.AutoAddPolicy())
client.connect("63.143.56.130", port=8822, username="aurorat", password=password, allow_agent=False, look_for_keys=False)
sftp = client.open_sftp()
root = "63.143.56.130_41341/Mods"
folders = [n for n in sftp.listdir(root) if "LockableStations" in n]
print("folders", folders)
if len(folders) != 1:
    raise SystemExit("folder count " + str(len(folders)))
remote = root + "/" + folders[0] + "/CoopTrace.dll"
sftp.put(str(local), remote)
with sftp.open(remote, "rb") as handle:
    remote_hash = hashlib.sha256(handle.read()).hexdigest()
local_hash = hashlib.sha256(local.read_bytes()).hexdigest()
print("remote", remote)
print("match", remote_hash == local_hash)
print("bytes", local.stat().st_size)
sftp.close()
client.close()
