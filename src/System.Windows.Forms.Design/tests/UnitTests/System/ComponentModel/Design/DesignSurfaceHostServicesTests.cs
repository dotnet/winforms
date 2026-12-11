// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel.Design.Serialization;

namespace System.ComponentModel.Design.Tests;

// Exercises the built-in filter, reference, selection and extender services that a DesignSurface provides,
// using only their public service interfaces. The root is a nonvisual component with a minimal root designer,
// so no window is created and the system clipboard is never touched.
public class DesignSurfaceHostServicesTests
{
    // The filter service hands each dictionary to the component's designer, pre-filter before post-filter,
    // and reports that a designer was found.
    [WinFormsFact]
    public void TypeDescriptorFilterService_SitedComponentWithFilterDesigner_RunsPreThenPostFiltersAndReturnsTrue()
    {
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out _);
        ITypeDescriptorFilterService filterService = GetService<ITypeDescriptorFilterService>(surface);
        FilteredComponent component = (FilteredComponent)host.CreateComponent(typeof(FilteredComponent), "filtered");
        RecordingFilterDesigner designer = Assert.IsType<RecordingFilterDesigner>(host.GetDesigner(component));
        Hashtable attributes = [];
        Hashtable events = [];
        Hashtable properties = [];
        designer.Calls.Clear();

        Assert.True(filterService.FilterAttributes(component, attributes));
        Assert.True(filterService.FilterEvents(component, events));
        Assert.True(filterService.FilterProperties(component, properties));

        Assert.Equal(
            [
                ("PreFilterAttributes", attributes),
                ("PostFilterAttributes", attributes),
                ("PreFilterEvents", events),
                ("PostFilterEvents", events),
                ("PreFilterProperties", properties),
                ("PostFilterProperties", properties)
            ],
            designer.Calls);
        Assert.Equal(["PostFilterAttributes"], attributes.Keys.Cast<string>());
        Assert.Equal(["PostFilterEvents"], events.Keys.Cast<string>());
        Assert.Equal(["PostFilterProperties"], properties.Keys.Cast<string>());
    }

    // A designer that does not implement IDesignerFilter still counts as a designer, so the service reports
    // success while leaving the member dictionaries untouched.
    [WinFormsFact]
    public void TypeDescriptorFilterService_DesignerWithoutFilter_ReturnsTrueWithoutChangingMembers()
    {
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out _);
        ITypeDescriptorFilterService filterService = GetService<ITypeDescriptorFilterService>(surface);
        IComponent component = host.CreateComponent(typeof(PlainDesignerComponent), "plain");
        Assert.IsType<PlainDesigner>(host.GetDesigner(component));
        Hashtable members = new() { ["Existing"] = "value" };

        Assert.True(filterService.FilterAttributes(component, members));
        Assert.True(filterService.FilterEvents(component, members));
        Assert.True(filterService.FilterProperties(component, members));

        Assert.Equal("value", Assert.Single(members.Values.Cast<object>()));
    }

    // Components that are not sited in a designer host have no designer, so the service reports that no
    // filtering took place, both before a component is added and after it has been destroyed.
    [WinFormsFact]
    public void TypeDescriptorFilterService_ComponentOutsideHost_ReturnsFalseWithoutChangingMembers()
    {
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out _);
        ITypeDescriptorFilterService filterService = GetService<ITypeDescriptorFilterService>(surface);
        using FilteredComponent unsited = new();
        FilteredComponent destroyed = (FilteredComponent)host.CreateComponent(typeof(FilteredComponent), "destroyed");
        host.DestroyComponent(destroyed);
        Hashtable members = [];

        foreach (IComponent component in new IComponent[] { unsited, destroyed })
        {
            Assert.False(filterService.FilterAttributes(component, members));
            Assert.False(filterService.FilterEvents(component, members));
            Assert.False(filterService.FilterProperties(component, members));
        }

        Assert.Empty(members);
    }

    // Each filter method validates both of its arguments before consulting any designer.
    [WinFormsFact]
    public void TypeDescriptorFilterService_NullArguments_ThrowArgumentNullException()
    {
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out _);
        ITypeDescriptorFilterService filterService = GetService<ITypeDescriptorFilterService>(surface);
        IComponent component = host.CreateComponent(typeof(FilteredComponent), "filtered");

        Assert.Throws<ArgumentNullException>("component", () => filterService.FilterAttributes(null!, new Hashtable()));
        Assert.Throws<ArgumentNullException>("component", () => filterService.FilterEvents(null!, new Hashtable()));
        Assert.Throws<ArgumentNullException>("component", () => filterService.FilterProperties(null!, new Hashtable()));
        Assert.Throws<ArgumentNullException>("attributes", () => filterService.FilterAttributes(component, null!));
        Assert.Throws<ArgumentNullException>("events", () => filterService.FilterEvents(component, null!));
        Assert.Throws<ArgumentNullException>("properties", () => filterService.FilterProperties(component, null!));
    }

    // The reference service exposes every sited component and every read-only content property beneath it,
    // named by the owning site name plus the property path, and resolves names without regard to case.
    [WinFormsFact]
    public void ReferenceService_SitedComponentsAndContentProperties_ResolveBySiteName()
    {
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out _);
        ReferenceOwner owner = (ReferenceOwner)host.CreateComponent(typeof(ReferenceOwner), "owner");
        IReferenceService referenceService = GetService<IReferenceService>(surface);

        Assert.Equal([host.RootComponent, owner, owner.Part, owner.Part.Leaf], referenceService.GetReferences());
        Assert.Equal("root", referenceService.GetName(host.RootComponent));
        Assert.Equal("owner", referenceService.GetName(owner));
        Assert.Equal("owner.Part", referenceService.GetName(owner.Part));
        Assert.Equal("owner.Part.Leaf", referenceService.GetName(owner.Part.Leaf));

        Assert.Same(owner, referenceService.GetComponent(owner));
        Assert.Same(owner, referenceService.GetComponent(owner.Part));
        Assert.Same(owner, referenceService.GetComponent(owner.Part.Leaf));
        Assert.Same(host.RootComponent, referenceService.GetComponent(host.RootComponent));

        Assert.Same(owner, referenceService.GetReference("owner"));
        Assert.Same(owner.Part, referenceService.GetReference("OWNER.part"));
        Assert.Same(owner.Part.Leaf, referenceService.GetReference("Owner.Part.Leaf"));
        Assert.Same(host.RootComponent, referenceService.GetReference("Root"));

        Assert.Equal([owner.Part], referenceService.GetReferences(typeof(ContentPart)));
        Assert.Equal([host.RootComponent, owner], referenceService.GetReferences(typeof(IComponent)));
        Assert.Empty(referenceService.GetReferences(typeof(string)));
    }

    // Objects and names the designer does not know about resolve to null, and null arguments are rejected.
    [WinFormsFact]
    public void ReferenceService_UnknownOrNullArguments_ReturnNullOrThrow()
    {
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out _);
        host.CreateComponent(typeof(ReferenceOwner), "owner");
        IReferenceService referenceService = GetService<IReferenceService>(surface);
        using ReferenceOwner unsited = new();

        Assert.Null(referenceService.GetComponent(unsited));
        Assert.Null(referenceService.GetComponent(unsited.Part));
        Assert.Null(referenceService.GetName(unsited.Part));
        Assert.Null(referenceService.GetReference("missing"));
        Assert.Null(referenceService.GetReference("owner.Missing"));
        Assert.Null(referenceService.GetReference(string.Empty));

        Assert.Throws<ArgumentNullException>("reference", () => referenceService.GetComponent(null!));
        Assert.Throws<ArgumentNullException>("reference", () => referenceService.GetName(null!));
        Assert.Throws<ArgumentNullException>("name", () => referenceService.GetReference(null!));
        Assert.Throws<ArgumentNullException>("baseType", () => referenceService.GetReferences(null!));
    }

    // After the reference list has been built, components added to or destroyed in the host are reflected in
    // later lookups, together with the content references they own.
    [WinFormsFact]
    public void ReferenceService_ComponentsAddedAndDestroyed_UpdateReferences()
    {
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out _);
        ReferenceOwner first = (ReferenceOwner)host.CreateComponent(typeof(ReferenceOwner), "first");
        IReferenceService referenceService = GetService<IReferenceService>(surface);
        Assert.Equal([host.RootComponent, first, first.Part, first.Part.Leaf], referenceService.GetReferences());

        ReferenceOwner second = (ReferenceOwner)host.CreateComponent(typeof(ReferenceOwner), "second");

        Assert.Same(second.Part, referenceService.GetReference("second.Part"));
        Assert.Same(second, referenceService.GetComponent(second.Part.Leaf));
        Assert.Equal([first.Part, second.Part], referenceService.GetReferences(typeof(ContentPart)));

        host.DestroyComponent(first);

        Assert.Null(referenceService.GetReference("first"));
        Assert.Null(referenceService.GetReference("first.Part"));
        Assert.Null(referenceService.GetComponent(first.Part));
        Assert.Null(referenceService.GetName(first.Part.Leaf));
        Assert.Equal([host.RootComponent, second, second.Part, second.Part.Leaf], referenceService.GetReferences());
    }

    // Renaming a site renames the component and every content reference beneath it, even when those names were
    // already resolved before the rename. The old names no longer resolve.
    [WinFormsFact]
    public void ReferenceService_RenamedComponent_RenamesComponentAndContentReferences()
    {
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out _);
        ReferenceOwner owner = (ReferenceOwner)host.CreateComponent(typeof(ReferenceOwner), "before");
        IReferenceService referenceService = GetService<IReferenceService>(surface);
        Assert.Equal("before", referenceService.GetName(owner));
        Assert.Equal("before.Part", referenceService.GetName(owner.Part));
        Assert.Equal("before.Part.Leaf", referenceService.GetName(owner.Part.Leaf));

        owner.Site!.Name = "after";

        Assert.Equal("after", referenceService.GetName(owner));
        Assert.Equal("after.Part", referenceService.GetName(owner.Part));
        Assert.Equal("after.Part.Leaf", referenceService.GetName(owner.Part.Leaf));
        Assert.Same(owner.Part, referenceService.GetReference("after.Part"));
        Assert.Null(referenceService.GetReference("before"));
        Assert.Null(referenceService.GetReference("before.Part"));
    }

    // Components that live in a nested container are not top-level references of the host's designer.
    [WinFormsFact]
    public void ReferenceService_NestedContainerComponent_IsNotAReference()
    {
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out _);
        ReferenceOwner owner = (ReferenceOwner)host.CreateComponent(typeof(ReferenceOwner), "owner");
        IReferenceService referenceService = GetService<IReferenceService>(surface);
        object[] before = referenceService.GetReferences();
        using INestedContainer nestedContainer = surface.CreateNestedContainer(owner, "nested");

        using Component nested = new();
        nestedContainer.Add(nested, "child");

        Assert.Equal(before, referenceService.GetReferences());
        Assert.Null(referenceService.GetComponent(nested));
        Assert.Null(referenceService.GetReference("child"));
    }

    // Replacing the selection notifies observers with a SelectionChanging event followed by SelectionChanged,
    // after which the service reports the new selection with the first component as the primary selection.
    // Re-applying an identical selection does not notify observers again.
    [WinFormsFact]
    public void SelectionService_ReplaceSelection_NotifiesChangingThenChangedOnlyWhenSelectionChanges()
    {
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out _);
        ISelectionService selectionService = GetService<ISelectionService>(surface);
        IComponent first = host.CreateComponent(typeof(Component), "first");
        IComponent second = host.CreateComponent(typeof(Component), "second");
        List<string> notifications = [];
        selectionService.SelectionChanging += (sender, e) =>
        {
            Assert.Same(selectionService, sender);
            Assert.Same(EventArgs.Empty, e);
            notifications.Add($"Changing:{selectionService.SelectionCount}");
        };
        selectionService.SelectionChanged += (sender, e) =>
        {
            Assert.Same(selectionService, sender);
            Assert.Same(EventArgs.Empty, e);
            notifications.Add($"Changed:{selectionService.SelectionCount}");
        };

        selectionService.SetSelectedComponents(new[] { first, second }, SelectionTypes.Replace);

        Assert.Equal(["Changing:2", "Changed:2"], notifications);
        Assert.Equal([first, second], selectionService.GetSelectedComponents().Cast<object>());
        Assert.Same(first, selectionService.PrimarySelection);
        Assert.True(selectionService.GetComponentSelected(second));
        Assert.False(selectionService.GetComponentSelected(host.RootComponent));

        notifications.Clear();
        selectionService.SetSelectedComponents(new[] { first, second }, SelectionTypes.Replace);
        selectionService.SetSelectedComponents(new[] { second }, SelectionTypes.Add);
        selectionService.SetSelectedComponents(new[] { host.RootComponent }, SelectionTypes.Remove);
        Assert.Empty(notifications);

        selectionService.SetSelectedComponents(new[] { second }, SelectionTypes.Replace);

        Assert.Equal(["Changing:1", "Changed:1"], notifications);
        Assert.Same(second, selectionService.PrimarySelection);
        Assert.False(selectionService.GetComponentSelected(first));
    }

    // Add, Remove, Toggle and Primary selection types each change the selection in their own way, and every
    // effective change is reported once. The returned collection is a snapshot that later changes do not touch.
    [WinFormsFact]
    public void SelectionService_SelectionTypes_ApplyExpectedChangesAndNotifyOncePerChange()
    {
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out _);
        ISelectionService selectionService = GetService<ISelectionService>(surface);
        IComponent first = host.CreateComponent(typeof(Component), "first");
        IComponent second = host.CreateComponent(typeof(Component), "second");
        IComponent third = host.CreateComponent(typeof(Component), "third");
        int changedCount = 0;
        selectionService.SelectionChanged += (sender, e) => changedCount++;

        selectionService.SetSelectedComponents(new[] { first }, SelectionTypes.Replace);
        ICollection snapshot = selectionService.GetSelectedComponents();
        selectionService.SetSelectedComponents(new[] { second, third }, SelectionTypes.Add);
        Assert.Equal([first, second, third], selectionService.GetSelectedComponents().Cast<object>());
        Assert.Equal([first], snapshot.Cast<object>());
        Assert.Equal(2, changedCount);

        selectionService.SetSelectedComponents(new[] { third }, SelectionTypes.Primary | SelectionTypes.Replace);
        Assert.Equal([third, second, first], selectionService.GetSelectedComponents().Cast<object>());
        Assert.Same(third, selectionService.PrimarySelection);
        Assert.Equal(3, changedCount);

        selectionService.SetSelectedComponents(new[] { third }, SelectionTypes.Primary | SelectionTypes.Replace);
        Assert.Equal(3, changedCount);

        selectionService.SetSelectedComponents(new[] { second }, SelectionTypes.Remove);
        Assert.Equal([third, first], selectionService.GetSelectedComponents().Cast<object>());
        Assert.Equal(4, changedCount);

        selectionService.SetSelectedComponents(new[] { first, second }, SelectionTypes.Toggle);
        Assert.Equal([third, second], selectionService.GetSelectedComponents().Cast<object>());
        Assert.Equal(5, changedCount);

        selectionService.SetSelectedComponents(null, SelectionTypes.Replace);
        Assert.Equal(0, selectionService.SelectionCount);
        Assert.Null(selectionService.PrimarySelection);
        Assert.Empty(selectionService.GetSelectedComponents());
        Assert.Equal(6, changedCount);
    }

    // Destroying a selected component drops it from the selection and notifies observers, while destroying an
    // unselected component leaves the selection and observers alone.
    [WinFormsFact]
    public void SelectionService_DestroyComponent_RemovesSelectedComponentAndNotifies()
    {
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out _);
        ISelectionService selectionService = GetService<ISelectionService>(surface);
        IComponent selected = host.CreateComponent(typeof(Component), "selected");
        IComponent kept = host.CreateComponent(typeof(Component), "kept");
        IComponent unselected = host.CreateComponent(typeof(Component), "unselected");
        selectionService.SetSelectedComponents(new[] { selected, kept }, SelectionTypes.Replace);
        List<string> notifications = [];
        selectionService.SelectionChanging += (sender, e) => notifications.Add("Changing");
        selectionService.SelectionChanged += (sender, e) => notifications.Add("Changed");

        host.DestroyComponent(unselected);
        Assert.Empty(notifications);
        Assert.Equal([selected, kept], selectionService.GetSelectedComponents().Cast<object>());

        host.DestroyComponent(selected);

        Assert.Equal(["Changing", "Changed"], notifications);
        Assert.Equal([kept], selectionService.GetSelectedComponents().Cast<object>());
        Assert.Same(kept, selectionService.PrimarySelection);
        Assert.False(selectionService.GetComponentSelected(selected));
    }

    // While a designer transaction is open, selection notifications are deferred and coalesced into a single
    // notification that is raised only when the outermost transaction closes.
    [WinFormsFact]
    public void SelectionService_ChangesDuringNestedTransactions_NotifyOnceWhenLastTransactionCloses()
    {
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out _);
        ISelectionService selectionService = GetService<ISelectionService>(surface);
        IComponent first = host.CreateComponent(typeof(Component), "first");
        IComponent second = host.CreateComponent(typeof(Component), "second");
        IComponent third = host.CreateComponent(typeof(Component), "third");
        selectionService.SetSelectedComponents(new[] { first }, SelectionTypes.Replace);
        List<string> notifications = [];
        selectionService.SelectionChanging += (sender, e) => notifications.Add("Changing");
        selectionService.SelectionChanged += (sender, e) =>
            notifications.Add($"Changed:{string.Join(",", selectionService.GetSelectedComponents().Cast<IComponent>().Select(c => c.Site!.Name))}");

        DesignerTransaction outer = host.CreateTransaction("outer");
        DesignerTransaction inner = host.CreateTransaction("inner");
        selectionService.SetSelectedComponents(new[] { second }, SelectionTypes.Replace);
        selectionService.SetSelectedComponents(new[] { third }, SelectionTypes.Add);
        host.DestroyComponent(second);
        inner.Commit();

        Assert.Empty(notifications);
        Assert.Equal([third], selectionService.GetSelectedComponents().Cast<object>());

        outer.Commit();

        Assert.Equal(["Changing", "Changed:third"], notifications);
    }

    // Exceptions thrown by SelectionChanged observers are swallowed for compatibility, so the exception does not
    // escape to the caller and the new selection still takes effect.
    [WinFormsFact]
    public void SelectionService_SelectionChangedHandlerThrows_SelectionStillApplied()
    {
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out _);
        ISelectionService selectionService = GetService<ISelectionService>(surface);
        IComponent component = host.CreateComponent(typeof(Component), "component");
        int changingCount = 0;
        int changedCount = 0;
        selectionService.SelectionChanging += (sender, e) => changingCount++;
        selectionService.SelectionChanged += (sender, e) =>
        {
            changedCount++;
            throw new InvalidOperationException();
        };

        selectionService.SetSelectedComponents(new[] { component }, SelectionTypes.Replace);

        Assert.Equal(1, changingCount);
        Assert.Equal(1, changedCount);
        Assert.Same(component, selectionService.PrimarySelection);
    }

    // Selection changes push the selected components' class names and a selection-size keyword into the help
    // service, replacing the context that the previous selection had pushed. Selecting only the root component
    // counts as no selection and uses general keywords.
    [WinFormsFact]
    public void SelectionService_SelectionChanged_UpdatesHelpContext()
    {
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out RecordingHelpService helpService);
        ISelectionService selectionService = GetService<ISelectionService>(surface);
        IComponent first = host.CreateComponent(typeof(Component), "first");
        IComponent second = host.CreateComponent(typeof(KeywordComponent), "second");
        string componentClass = typeof(Component).FullName!;
        string rootClass = typeof(TestRootComponent).FullName!;
        helpService.Calls.Clear();

        selectionService.SetSelectedComponents(new[] { first }, SelectionTypes.Replace);
        Assert.Equal(
            [
                "Remove:Selection=None",
                $"Add:Keyword={componentClass}:F1Keyword",
                "Add:Selection=Single:FilterKeyword"
            ],
            helpService.Calls);

        helpService.Calls.Clear();
        selectionService.SetSelectedComponents(new[] { second }, SelectionTypes.Add);
        Assert.Equal(
            [
                $"Remove:Keyword={componentClass}",
                "Remove:Selection=Single",
                $"Add:Keyword={componentClass}:F1Keyword",
                "Add:Keyword=CustomHelpKeyword:F1Keyword",
                "Add:Selection=Multiple:FilterKeyword"
            ],
            helpService.Calls);

        helpService.Calls.Clear();
        selectionService.SetSelectedComponents(new[] { host.RootComponent }, SelectionTypes.Replace);
        Assert.Equal(
            [
                $"Remove:Keyword={componentClass}",
                "Remove:Keyword=CustomHelpKeyword",
                "Remove:Selection=Multiple",
                $"Add:Keyword={rootClass}:GeneralKeyword",
                "Add:Selection=None:FilterKeyword"
            ],
            helpService.Calls);
    }

    // Null components are rejected by selection queries and by selection changes.
    [WinFormsFact]
    public void SelectionService_NullComponents_ThrowArgumentNullException()
    {
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out _);
        ISelectionService selectionService = GetService<ISelectionService>(surface);
        IComponent component = host.CreateComponent(typeof(Component), "component");

        Assert.Throws<ArgumentNullException>("component", () => selectionService.GetComponentSelected(null!));
        Assert.Throws<ArgumentNullException>("components", () => selectionService.SetSelectedComponents(new IComponent?[] { component, null }, SelectionTypes.Replace));
        Assert.Throws<ArgumentNullException>("components", () => selectionService.SetSelectedComponents(new IComponent?[] { null }, SelectionTypes.Primary | SelectionTypes.Replace));
    }

    // Registering extender providers with the surface makes their extended properties visible on the components
    // they can extend. Unregistering one provider removes only its property, and registering it again restores it,
    // without the caller refreshing any type descriptors.
    [WinFormsFact]
    public void ExtenderProviderService_AddAndRemoveProvider_UpdatesAvailableProperties()
    {
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out _);
        IExtenderProviderService providerService = GetService<IExtenderProviderService>(surface);
        IExtenderListService listService = GetService<IExtenderListService>(surface);
        IComponent extendable = host.CreateComponent(typeof(ExtendableComponent), "extendable");
        IComponent other = host.CreateComponent(typeof(Component), "other");
        using NoteExtenderProvider provider = new();
        FlagExtenderProvider flagProvider = new();
        Assert.Null(TypeDescriptor.GetProperties(extendable)["Note"]);
        Assert.Null(TypeDescriptor.GetProperties(extendable)["Flag"]);

        providerService.AddExtenderProvider(flagProvider);
        providerService.AddExtenderProvider(provider);

        PropertyDescriptor note = Assert.IsAssignableFrom<PropertyDescriptor>(TypeDescriptor.GetProperties(extendable)["Note"]);
        Assert.NotNull(TypeDescriptor.GetProperties(extendable)["Flag"]);
        Assert.Null(TypeDescriptor.GetProperties(other)["Note"]);
        Assert.Null(TypeDescriptor.GetProperties(other)["Flag"]);
        note.SetValue(extendable, "hello");
        Assert.Equal("hello", provider.GetNote(extendable));
        Assert.Equal("hello", note.GetValue(extendable));

        providerService.RemoveExtenderProvider(provider);

        Assert.Equal([flagProvider], listService.GetExtenderProviders());
        Assert.Null(TypeDescriptor.GetProperties(extendable)["Note"]);
        Assert.NotNull(TypeDescriptor.GetProperties(extendable)["Flag"]);

        providerService.AddExtenderProvider(provider);

        note = Assert.IsAssignableFrom<PropertyDescriptor>(TypeDescriptor.GetProperties(extendable)["Note"]);
        Assert.Equal("hello", note.GetValue(extendable));
        Assert.NotNull(TypeDescriptor.GetProperties(extendable)["Flag"]);
    }

    // An extender provider that is itself a component in the designer is registered when it is added to the
    // host and unregistered when it is destroyed, so the property it extends appears and disappears accordingly
    // while properties from other registered providers remain available.
    [WinFormsFact]
    public void ExtenderProviderService_ProviderComponentAddedAndDestroyed_UpdatesAvailableProperties()
    {
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out _);
        IExtenderProviderService providerService = GetService<IExtenderProviderService>(surface);
        IExtenderListService listService = GetService<IExtenderListService>(surface);
        IComponent extendable = host.CreateComponent(typeof(ExtendableComponent), "extendable");
        FlagExtenderProvider flagProvider = new();
        providerService.AddExtenderProvider(flagProvider);
        Assert.Null(TypeDescriptor.GetProperties(extendable)["Note"]);
        Assert.NotNull(TypeDescriptor.GetProperties(extendable)["Flag"]);

        NoteExtenderProvider provider = (NoteExtenderProvider)host.CreateComponent(typeof(NoteExtenderProvider), "notes");

        Assert.Contains(provider, listService.GetExtenderProviders());
        Assert.NotNull(TypeDescriptor.GetProperties(extendable)["Note"]);
        Assert.Null(TypeDescriptor.GetProperties(provider)["Note"]);

        host.DestroyComponent(provider);

        Assert.Equal([flagProvider], listService.GetExtenderProviders());
        Assert.Null(TypeDescriptor.GetProperties(extendable)["Note"]);
        Assert.NotNull(TypeDescriptor.GetProperties(extendable)["Flag"]);
    }

    private static DesignSurface CreateSurface(out IDesignerHost host, out RecordingHelpService helpService)
    {
        // Supplying a help service keeps selection changes from waiting for one on Application.Idle.
        helpService = new RecordingHelpService();
        ServiceContainer parentServices = new();
        parentServices.AddService(typeof(IHelpService), helpService);
        DesignSurface surface = new(parentServices);
        surface.BeginLoad(new RootLoader());
        Assert.True(surface.IsLoaded);
        host = GetService<IDesignerHost>(surface);
        Assert.IsType<TestRootComponent>(host.RootComponent);
        return surface;
    }

    private static T GetService<T>(DesignSurface surface) where T : class
        => Assert.IsAssignableFrom<T>(surface.GetService(typeof(T)));

    private sealed class RootLoader : DesignerLoader
    {
        public override void BeginLoad(IDesignerLoaderHost host)
        {
            host.CreateComponent(typeof(TestRootComponent), "root");
            host.EndLoad(nameof(TestRootComponent), successful: true, errorCollection: null);
        }

        public override void Dispose()
        {
        }
    }

    [Designer(typeof(TestRootDesigner), typeof(IRootDesigner))]
    private sealed class TestRootComponent : Component
    {
    }

    private sealed class TestRootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    [Designer(typeof(RecordingFilterDesigner))]
    private sealed class FilteredComponent : Component
    {
    }

    private sealed class RecordingFilterDesigner : ComponentDesigner
    {
        public List<(string Hook, IDictionary Members)> Calls { get; } = [];

        protected override void PreFilterAttributes(IDictionary attributes) => Calls.Add((nameof(PreFilterAttributes), attributes));

        protected override void PostFilterAttributes(IDictionary attributes) => Record(nameof(PostFilterAttributes), attributes);

        protected override void PreFilterEvents(IDictionary events) => Calls.Add((nameof(PreFilterEvents), events));

        protected override void PostFilterEvents(IDictionary events) => Record(nameof(PostFilterEvents), events);

        protected override void PreFilterProperties(IDictionary properties) => Calls.Add((nameof(PreFilterProperties), properties));

        protected override void PostFilterProperties(IDictionary properties) => Record(nameof(PostFilterProperties), properties);

        private void Record(string hook, IDictionary members)
        {
            Calls.Add((hook, members));

            // Only the service's own dictionaries are tagged; TypeDescriptor's internal queries are left intact.
            if (members is Hashtable && members.Count == 0)
            {
                members[hook] = hook;
            }
        }
    }

    [Designer(typeof(PlainDesigner))]
    private sealed class PlainDesignerComponent : Component
    {
    }

    private sealed class PlainDesigner : IDesigner
    {
        public IComponent Component { get; private set; } = null!;

        public DesignerVerbCollection Verbs { get; } = [];

        public void DoDefaultAction()
        {
        }

        public void Initialize(IComponent component) => Component = component;

        public void Dispose()
        {
        }
    }

    private sealed class ReferenceOwner : Component
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public ContentPart Part { get; } = new();
    }

    private sealed class ContentPart
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public ContentLeaf Leaf { get; } = new();

        // Read-write content properties are not walked by the reference service.
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public ContentLeaf Writable { get; set; } = new();
    }

    private sealed class ContentLeaf
    {
    }

    [HelpKeyword("CustomHelpKeyword")]
    private sealed class KeywordComponent : Component
    {
    }

    private sealed class ExtendableComponent : Component
    {
    }

    [ProvideProperty("Note", typeof(IComponent))]
    private sealed class NoteExtenderProvider : Component, IExtenderProvider
    {
        private readonly Dictionary<IComponent, string?> _notes = [];

        public bool CanExtend(object extendee) => extendee is ExtendableComponent;

        public string? GetNote(IComponent component) => _notes.TryGetValue(component, out string? note) ? note : null;

        public void SetNote(IComponent component, string? value) => _notes[component] = value;
    }

    [ProvideProperty("Flag", typeof(IComponent))]
    private sealed class FlagExtenderProvider : IExtenderProvider
    {
        private readonly HashSet<IComponent> _flagged = [];

        public bool CanExtend(object extendee) => extendee is ExtendableComponent;

        public bool GetFlag(IComponent component) => _flagged.Contains(component);

        public void SetFlag(IComponent component, bool value)
        {
            if (value)
            {
                _flagged.Add(component);
            }
            else
            {
                _flagged.Remove(component);
            }
        }
    }

    private sealed class RecordingHelpService : IHelpService
    {
        public List<string> Calls { get; } = [];

        public void AddContextAttribute(string name, string value, HelpKeywordType keywordType) => Calls.Add($"Add:{name}={value}:{keywordType}");

        public void RemoveContextAttribute(string name, string value) => Calls.Add($"Remove:{name}={value}");

        public void ClearContextAttributes() => Calls.Add("Clear");

        public IHelpService CreateLocalContext(HelpContextType contextType) => throw new NotSupportedException();

        public void RemoveLocalContext(IHelpService localContext) => throw new NotSupportedException();

        public void ShowHelpFromKeyword(string helpKeyword) => throw new NotSupportedException();

        public void ShowHelpFromUrl(string helpUrl) => throw new NotSupportedException();
    }
}
