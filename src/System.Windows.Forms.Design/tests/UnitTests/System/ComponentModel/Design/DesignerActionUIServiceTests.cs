// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Windows.Forms.Design;
using Moq;

namespace System.ComponentModel.Design.Tests;

/// <summary>
///  Tests smart-tag UI requests and auto-show decisions without creating a designer pane.
/// </summary>
public class DesignerActionUIServiceTests
{
    [StaTheory]
    [InlineData(DesignerActionUIStateChangeType.Show, true)]
    [InlineData(DesignerActionUIStateChangeType.Hide, true)]
    [InlineData(DesignerActionUIStateChangeType.Refresh, true)]
    [InlineData(DesignerActionUIStateChangeType.Show, false)]
    [InlineData(DesignerActionUIStateChangeType.Hide, false)]
    [InlineData(DesignerActionUIStateChangeType.Refresh, false)]
    public void UIRequest_RaisesStateChange(DesignerActionUIStateChangeType changeType, bool hasComponent)
    {
        // A request notifies the host once, preserving the target even when it is null.
        using Component? component = hasComponent ? new Component() : null;
        using DesignerActionService actionService = new(null);
        using DesignerActionUIService service = CreateUIService(actionService);
        List<(object? Sender, DesignerActionUIStateChangeEventArgs Args)> requests = [];
        service.DesignerActionUIStateChange += (sender, args) => requests.Add((sender, args));

        switch (changeType)
        {
            case DesignerActionUIStateChangeType.Show:
                service.ShowUI(component);
                break;
            case DesignerActionUIStateChangeType.Hide:
                service.HideUI(component);
                break;
            case DesignerActionUIStateChangeType.Refresh:
                service.Refresh(component);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(changeType));
        }

        var (sender, args) = Assert.Single(requests);
        Assert.Same(service, sender);
        Assert.Same(component, args.RelatedObject);
        Assert.Equal(changeType, args.ChangeType);
    }

    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShouldAutoShow_NoActionItems_ReturnsFalse(bool registerEmptyList)
    {
        // Even when the host permits auto-show, there must be something to show.
        using Component component = new();
        using DesignerActionService actionService = new(null);
        if (registerEmptyList)
        {
            actionService.Add(component, new DesignerActionList(component) { AutoShow = true });
        }

        using DesignerActionUIService service = CreateUIService(actionService, CreateHostOptions(autoShow: true));

        Assert.False(service.ShouldAutoShow(component));
    }

    [StaFact]
    public void ShouldAutoShow_OptionServiceWithoutAutoShowOption_UsesActionList()
    {
        // An option service without an auto-show setting does not veto an eligible list.
        using Component component = new();
        using DesignerActionService actionService = new(null);
        actionService.Add(component, new TestActionList(component) { AutoShow = true });
        using DesignerActionUIService service = CreateUIService(actionService, Mock.Of<DesignerOptionService>());

        Assert.True(service.ShouldAutoShow(component));
    }

    [StaTheory]
    [InlineData(null, false, false)]
    [InlineData(null, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    public void ShouldAutoShow_ActionLists_RespectsHostOption(
        bool? hostAutoShow,
        bool hasAutoShowList,
        bool expected)
    {
        // A later list can opt in, but an explicit host opt-out vetoes it.
        using Component component = new();
        using DesignerActionService actionService = new(null);
        actionService.Add(component, new TestActionList(component) { AutoShow = false });
        if (hasAutoShowList)
        {
            actionService.Add(component, new TestActionList(component) { AutoShow = true });
        }

        using DesignerActionUIService service = CreateUIService(
            actionService,
            hostAutoShow is bool autoShow ? CreateHostOptions(autoShow) : null);

        Assert.Equal(expected, service.ShouldAutoShow(component));
    }

    private static DesignerActionUIService CreateUIService(
        DesignerActionService actionService,
        DesignerOptionService? optionService = null)
    {
        Mock<IDesignerHost> host = new();
        host.Setup(h => h.GetService(typeof(IDesignerHost))).Returns(host.Object);
        host.Setup(h => h.GetService(typeof(DesignerActionService))).Returns(actionService);
        if (optionService is not null)
        {
            host.Setup(h => h.GetService(typeof(DesignerOptionService))).Returns(optionService);
        }

        return new DesignerActionUIService(host.Object);
    }

    private static WindowsFormsDesignerOptionService CreateHostOptions(bool autoShow)
    {
        WindowsFormsDesignerOptionService optionService = new();
        optionService.CompatibilityOptions.ObjectBoundSmartTagAutoShow = autoShow;
        return optionService;
    }

    /// <summary>
    ///  Supplies a nonempty action list that the action service can return for a component.
    /// </summary>
    private sealed class TestActionList(IComponent component) : DesignerActionList(component)
    {
        /// <inheritdoc/>
        public override DesignerActionItemCollection GetSortedActionItems()
            => [new DesignerActionTextItem("Test action", "Test")];
    }
}
