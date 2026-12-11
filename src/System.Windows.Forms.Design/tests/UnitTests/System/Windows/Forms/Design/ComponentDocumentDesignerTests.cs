// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing.Design;

namespace System.Windows.Forms.Design.Tests;

public class ComponentDocumentDesignerTests
{
    // Initializing the designer for a component, or for no component at all, is not supported and
    // reports the by-design message instead of becoming a usable root designer.
    [Fact]
    public void Designer_ThrowsNotImplementedException()
    {
        ComponentDocumentDesigner designer = new();
        using Timer timer = new();
        Action action = () => designer.Initialize(timer);
        action.Should().Throw<NotImplementedException>().WithMessage(SR.NotImplementedByDesign);

        action = () => designer.Initialize(null!);
        action.Should().Throw<NotImplementedException>().WithMessage(SR.NotImplementedByDesign);
    }

    // The designer exposes no design surface control, so reading Control fails explicitly.
    [Fact]
    public void Control_Get_ThrowsNotImplementedException()
    {
        ComponentDocumentDesigner designer = new();
        Action action = () => _ = designer.Control;
        action.Should().Throw<NotImplementedException>().WithMessage(SR.NotImplementedByDesign);
    }

    // Component tray layout options cannot be read or changed because no tray is hosted.
    [Theory]
    [BoolData]
    public void TrayProperties_GetSet_ThrowNotImplementedException(bool value)
    {
        ComponentDocumentDesigner designer = new();

        Action getAutoArrange = () => _ = designer.TrayAutoArrange;
        Action setAutoArrange = () => designer.TrayAutoArrange = value;
        Action getLargeIcon = () => _ = designer.TrayLargeIcon;
        Action setLargeIcon = () => designer.TrayLargeIcon = value;

        getAutoArrange.Should().Throw<NotImplementedException>().WithMessage(SR.NotImplementedByDesign);
        setAutoArrange.Should().Throw<NotImplementedException>().WithMessage(SR.NotImplementedByDesign);
        getLargeIcon.Should().Throw<NotImplementedException>().WithMessage(SR.NotImplementedByDesign);
        setLargeIcon.Should().Throw<NotImplementedException>().WithMessage(SR.NotImplementedByDesign);
    }

    // As a root designer it provides no view for any view technology, including undefined values.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(-1)]
    [InlineData(3)]
    public void IRootDesigner_GetView_ThrowsNotImplementedException(int technology)
    {
        IRootDesigner designer = new ComponentDocumentDesigner();
        Action action = () => designer.GetView((ViewTechnology)technology);
        action.Should().Throw<NotImplementedException>().WithMessage(SR.NotImplementedByDesign);
    }

    // As a root designer it does not advertise any supported view technologies.
    [Fact]
    public void IRootDesigner_SupportedTechnologies_ThrowsNotImplementedException()
    {
        IRootDesigner designer = new ComponentDocumentDesigner();
        Action action = () => _ = designer.SupportedTechnologies;
        action.Should().Throw<NotImplementedException>();
    }

    // Disposing through the public IDisposable entry reaches the unsupported cleanup and throws,
    // so callers cannot treat the designer as having released any resources.
    [Fact]
    public void Dispose_ThrowsNotImplementedException()
    {
        ComponentDocumentDesigner designer = new();
        Action action = designer.Dispose;
        action.Should().Throw<NotImplementedException>().WithMessage(SR.NotImplementedByDesign);
    }

    // The protected cleanup override throws for both explicit disposal and finalizer-style calls.
    [Theory]
    [BoolData]
    public void Dispose_Disposing_ThrowsNotImplementedException(bool disposing)
    {
        SubComponentDocumentDesigner designer = new();
        Action action = () => designer.Dispose(disposing);
        action.Should().Throw<NotImplementedException>().WithMessage(SR.NotImplementedByDesign);
    }

    // Protected extension points for toolbox support and property filtering are unsupported as well.
    [Fact]
    public void ProtectedMembers_ThrowNotImplementedException()
    {
        SubComponentDocumentDesigner designer = new();

        Action getToolSupported = () => designer.GetToolSupported(new ToolboxItem());
        Action preFilterProperties = () => designer.PreFilterProperties(new Hashtable());

        getToolSupported.Should().Throw<NotImplementedException>().WithMessage(SR.NotImplementedByDesign);
        preFilterProperties.Should().Throw<NotImplementedException>().WithMessage(SR.NotImplementedByDesign);
    }

    // The explicit toolbox, drag-and-drop and type descriptor filter interfaces do not provide a working
    // nonvisual document host; every member fails instead of silently accepting work.
    [Fact]
    public void ExplicitInterfaceMembers_ThrowNotImplementedException()
    {
        ComponentDocumentDesigner designer = new();
        IToolboxUser toolboxUser = designer;
        IOleDragClient dragClient = designer;
        ITypeDescriptorFilterService filterService = designer;
        ToolboxItem tool = new(typeof(Button));
        using Component component = new();

        Action canModifyComponents = () => _ = dragClient.CanModifyComponents;
        canModifyComponents.Should().Throw<NotImplementedException>().WithMessage(SR.NotImplementedByDesign);

        Action[] actions =
        [
            () => toolboxUser.GetToolSupported(tool),
            () => toolboxUser.ToolPicked(tool),
            () => dragClient.AddComponent(component, "component1", firstAdd: true),
            () => dragClient.IsDropOk(component),
            () => dragClient.GetDesignerControl(),
            () => dragClient.GetControlForComponent(component),
            () => filterService.FilterAttributes(component, new Hashtable()),
            () => filterService.FilterEvents(component, new Hashtable()),
            () => filterService.FilterProperties(component, new Hashtable()),
        ];

        foreach (Action action in actions)
        {
            action.Should().Throw<NotImplementedException>();
        }
    }

    private class SubComponentDocumentDesigner : ComponentDocumentDesigner
    {
        public new void Dispose(bool disposing) => base.Dispose(disposing);

        public new bool GetToolSupported(ToolboxItem tool) => base.GetToolSupported(tool);

        public new void PreFilterProperties(IDictionary properties) => base.PreFilterProperties(properties);
    }
}
