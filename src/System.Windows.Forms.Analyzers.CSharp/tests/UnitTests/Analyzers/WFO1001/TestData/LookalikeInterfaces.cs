using System;
using Lookalike = Contoso.System.Windows.Forms;
using WinForms = System.Windows.Forms;

namespace Contoso.System.Windows.Forms
{
    internal interface IDataObject
    {
        void DoStuff();
    }

    internal interface ITypedDataObject
    {
        void DoTypedStuff();
    }
}

namespace Contoso.Consumers
{
    internal class LookalikeOnly : Lookalike.IDataObject
    {
        public void DoStuff() { }
    }

    internal class RealWithLookalikeTyped : WinForms.IDataObject, Lookalike.ITypedDataObject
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
        public void DoTypedStuff() { }
    }
}
