using System.Windows.Forms;

namespace System.Windows.Forms.Analyzers.CSharp.Tests;

internal partial class PartialUntyped
{
    public string[] GetFormats(bool autoConvert) => ["thing1"];
    public string[] GetFormats() => ["thing1"];
    public void SetData(string format, bool autoConvert, object? data) { }
    public void SetData(string format, object? data) { }
    public void SetData(Type format, object? data) { }
    public void SetData(object? data) { }
}

internal partial class PartialUntyped : IDataObject
{
    public object? GetData(string format, bool autoConvert) => null;
    public object? GetData(string format) => null;
    public object? GetData(Type format) => null;
    public bool GetDataPresent(string format, bool autoConvert) => false;
    public bool GetDataPresent(string format) => false;
    public bool GetDataPresent(Type format) => false;
}

internal class Outer
{
    internal class NestedUntyped : IDataObject
    {
        public object? GetData(string format, bool autoConvert) => null;
        public object? GetData(string format) => null;
        public object? GetData(Type format) => null;
        public bool GetDataPresent(string format, bool autoConvert) => false;
        public bool GetDataPresent(string format) => false;
        public bool GetDataPresent(Type format) => false;
        public string[] GetFormats(bool autoConvert) => ["thing1"];
        public string[] GetFormats() => ["thing1"];
        public void SetData(string format, bool autoConvert, object? data) { }
        public void SetData(string format, object? data) { }
        public void SetData(Type format, object? data) { }
        public void SetData(object? data) { }
    }
}

internal class GenericUntyped<T> : IDataObject
{
    public object? GetData(string format, bool autoConvert) => null;
    public object? GetData(string format) => null;
    public object? GetData(Type format) => null;
    public bool GetDataPresent(string format, bool autoConvert) => false;
    public bool GetDataPresent(string format) => false;
    public bool GetDataPresent(Type format) => false;
    public string[] GetFormats(bool autoConvert) => ["thing1"];
    public string[] GetFormats() => ["thing1"];
    public void SetData(string format, bool autoConvert, object? data) { }
    public void SetData(string format, object? data) { }
    public void SetData(Type format, object? data) { }
    public void SetData(object? data) { }
}
