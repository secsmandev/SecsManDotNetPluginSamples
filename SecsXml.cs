namespace SecsMan.Plugins.Sample.EAP01;

internal static class SecsXml
{
    public static XElement List(params object[] items) => new("List", items);
    public static XElement A(string value) => new("ASCII", value);
    public static XElement U1(byte value) => new("U1", value);
    public static XElement U2(ushort value) => new("U2", value);
    public static XElement U4(uint value) => new("U4", value);
    public static XElement B(byte value) => new("Binary", value.ToString("X2", CultureInfo.InvariantCulture));
    public static XElement Bool(bool value) => new("Boolean", value);
    public static XElement Attribute(string name, XElement value) => List(A(name), value);

    public static XElement[] Items(XElement item, int? count = null)
    {
        var items = item.Elements().ToArray();
        if (item.Name != "List" || count is not null && items.Length != count)
            throw new InvalidDataException($"Expected List[{count?.ToString() ?? "*"}]: {item}");
        return items;
    }

    public static XElement Body(XElement message)
    {
        var items = message.Elements().ToArray();
        if (items.Length != 1) throw new InvalidDataException($"Expected one root item: {message}");
        return items[0];
    }

    public static uint Number(XElement item)
    {
        if (item.HasElements) throw new InvalidDataException($"Expected an unsigned scalar: {item}");
        var style = item.Name == "Binary" ? NumberStyles.AllowHexSpecifier : NumberStyles.None;
        if (item.Name != "Binary" && item.Name != "U1" && item.Name != "U2" && item.Name != "U4" && item.Name != "U8" ||
            !uint.TryParse(item.Value, style, CultureInfo.InvariantCulture, out var value))
            throw new InvalidDataException($"Expected an unsigned scalar: {item}");
        return value;
    }

    public static string Text(XElement item, bool allowEmpty = false)
    {
        if (item.HasElements || item.Name != "ASCII" && item.Name != "JIS8" ||
            !allowEmpty && string.IsNullOrWhiteSpace(item.Value))
            throw new InvalidDataException($"Expected a text scalar: {item}");
        return item.Value;
    }

    public static void Ack(XElement item, params uint[] accepted)
    {
        if (!accepted.Contains(Number(item)))
            throw new InvalidOperationException($"Equipment rejected the request: {item}");
    }

    public static void Success(XElement item)
    {
        var items = Items(item, 2);
        Ack(items[0], 0);
        Items(items[1], 0);
    }
}
