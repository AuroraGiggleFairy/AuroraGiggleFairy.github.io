// One DLC cosmetic pack: its key, name and items.
public sealed class HideDlcPack
{
	public readonly string Key;
	public readonly string ComboName;

	public HideDlcPack(string key, string comboName)
	{
		Key = key;
		ComboName = comboName;
	}
}
