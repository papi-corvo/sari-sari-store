namespace SariSariStore.Models;

/// <summary>Simple key/value store settings (store name, owner PIN, ...).</summary>
public class Setting
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
}
