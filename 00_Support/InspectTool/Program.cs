using System;
using System.IO;
using ICSharpCode.Decompiler;
using ICSharpCode.Decompiler.CSharp;

class Program
{
    static void Main()
    {
        string dllPath = @"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die\7DaysToDie_Data\Managed\Assembly-CSharp.dll";
        var decompiler = new CSharpDecompiler(dllPath, new DecompilerSettings());
        var str = decompiler.DecompileTypeAsString(new ICSharpCode.Decompiler.TypeSystem.FullTypeName("Chunk"));
        int idx = str.IndexOf("blockShapeModelEntity.GetRotation");
        if (idx >= 0)
        {
            Console.WriteLine(str.Substring(idx, Math.Min(1200, str.Length - idx)));
        }
    }
}
