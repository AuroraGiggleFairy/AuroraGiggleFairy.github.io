using System;
using System.Globalization;
Console.WriteLine(CultureInfo.CurrentCulture.Name);
string[] samples = new string[] {
  "Wooden Bow",
  "[FFA94D][Ammo][-] Arrow, Iron",
  "[FFA94D][Ammo][-] Arrow, Stone",
  "[cccc01]Wooden Bow",
  "[dddd02][FFA94D][Ammo][-] Arrow, Iron",
  "[dddd01][FFA94D][Ammo][-] Arrow, Stone",
  "[eeee01]Stone",
  "[eeee02]Iron",
  "Ammo/Weapons",
  "Tools/Traps",
  "Food/Cooking",
  "Basics"
};
var list = new System.Collections.Generic.List<string>(samples);
list.Sort((a,b) => string.Compare(a,b, StringComparison.CurrentCulture));
Console.WriteLine("--- CurrentCulture ---");
foreach (var s in list) Console.WriteLine(s);
list.Sort((a,b) => string.Compare(a,b, StringComparison.Ordinal));
Console.WriteLine("--- Ordinal ---");
foreach (var s in list) Console.WriteLine(s);
