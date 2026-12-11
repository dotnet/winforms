// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing;
using System.Drawing.Design;
using Moq;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Exercises PictureBox smart tags and notifications in a designer host.
/// </summary>
public sealed class PictureBoxDesignerActionIntegrationTests
{
    // Scenario: Switching the selected PictureBox into and out of AutoSize updates its resize handles without replacing its image.
    [WinFormsTheory]
    [InlineData(PictureBoxSizeMode.Normal)]
    [InlineData(PictureBoxSizeMode.StretchImage)]
    [InlineData(PictureBoxSizeMode.CenterImage)]
    [InlineData(PictureBoxSizeMode.Zoom)]
    public void SizeMode_SmartTagUpdatesSelectionRulesAndNotifiesHost(PictureBoxSizeMode initialMode)
    {
        using Bitmap image = new(12, 8);
        using DesignSurface surface = new(typeof(DesignerRoot));
        var (pictureBox, designer, actions) = CreateSelectedPictureBox(surface);
        pictureBox.Image = image;
        pictureBox.SizeMode = initialMode;

        var actionItem = Assert.Single(actions.GetSortedActionItems().OfType<DesignerActionPropertyItem>());
        PropertyDescriptor actionProperty = TypeDescriptor.GetProperties(actions)[actionItem.MemberName]!;
        List<ComponentChangedEventArgs> changes = RecordChanges(surface, pictureBox, nameof(PictureBox.SizeMode));
        const SelectionRules MoveAndShow = SelectionRules.Moveable | SelectionRules.Visible;
        Assert.Equal(MoveAndShow | SelectionRules.AllSizeable, designer.SelectionRules);
        Assert.Equal(initialMode, actionProperty.GetValue(actions));

        actionProperty.SetValue(actions, PictureBoxSizeMode.AutoSize);

        Assert.Equal(PictureBoxSizeMode.AutoSize, pictureBox.SizeMode);
        Assert.Equal(PictureBoxSizeMode.AutoSize, actionProperty.GetValue(actions));
        Assert.Equal(MoveAndShow, designer.SelectionRules);
        Assert.Equal(image.Size, pictureBox.Size);
        Assert.Same(image, pictureBox.Image);

        actionProperty.SetValue(actions, initialMode);

        Assert.Equal(initialMode, pictureBox.SizeMode);
        Assert.Equal(initialMode, actionProperty.GetValue(actions));
        Assert.Equal(MoveAndShow | SelectionRules.AllSizeable, designer.SelectionRules);
        Assert.Same(image, pictureBox.Image);
        Assert.Collection(
            changes,
            change =>
            {
                Assert.Equal(initialMode, change.OldValue);
                Assert.Equal(PictureBoxSizeMode.AutoSize, change.NewValue);
            },
            change =>
            {
                Assert.Equal(PictureBoxSizeMode.AutoSize, change.OldValue);
                Assert.Equal(initialMode, change.NewValue);
            });
    }

    // Scenario: Accepting an image assigns or replaces the selected PictureBox's image and reports the old and new values.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChooseImage_AcceptUpdatesImageAndNotifiesHost(bool hasExistingImage)
    {
        using Bitmap? original = hasExistingImage ? new Bitmap(6, 4) : null;
        using Bitmap replacement = new(12, 8);
        using (DesignSurface surface = new(typeof(DesignerRoot)))
        {
            var (pictureBox, _, actions) = CreateSelectedPictureBox(surface);
            pictureBox.Image = original;
            pictureBox.SizeMode = PictureBoxSizeMode.AutoSize;
            List<ComponentChangedEventArgs> changes = RecordChanges(surface, pictureBox, nameof(PictureBox.Image));

            InvokeChooseImage(pictureBox, actions, _ => replacement);

            Assert.Same(replacement, pictureBox.Image);
            Assert.Equal(replacement.Size, pictureBox.Size);
            ComponentChangedEventArgs change = Assert.Single(changes);
            Assert.Same(original, change.OldValue);
            Assert.Same(replacement, change.NewValue);
        }

        if (original is not null)
        {
            Assert.Equal(new Size(6, 4), original.Size);
        }

        Assert.Equal(new Size(12, 8), replacement.Size);
    }

    // Scenario: Previewing a candidate and cancelling leaves the original image, its size and its pixels untouched.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChooseImage_PreviewAndCancelKeepOriginalImageWithoutNotifyingHost(bool hasExistingImage)
    {
        using Bitmap? original = hasExistingImage ? new Bitmap(12, 8) : null;
        using Bitmap candidate = new(5, 5);
        using Bitmap preview = new(5, 5);
        using Graphics previewGraphics = Graphics.FromImage(preview);
        original?.SetPixel(2, 2, Color.Blue);
        candidate.SetPixel(2, 2, Color.Red);
        using DesignSurface surface = new(typeof(DesignerRoot));
        var (pictureBox, _, actions) = CreateSelectedPictureBox(surface);
        pictureBox.Image = original;
        pictureBox.SizeMode = PictureBoxSizeMode.AutoSize;
        Size originalSize = pictureBox.Size;
        var changeService = Assert.IsAssignableFrom<IComponentChangeService>(surface.GetService(typeof(IComponentChangeService)));
        List<ComponentChangedEventArgs> changes = RecordChanges(surface, pictureBox);
        changeService.ComponentChanging += (_, e) =>
        {
            if (ReferenceEquals(e.Component, pictureBox))
            {
                Assert.Fail("Previewing or cancelling should not request checkout for the PictureBox.");
            }
        };

        PropertyDescriptor imageProperty = TypeDescriptor.GetProperties(pictureBox)[nameof(PictureBox.Image)]!;
        var imageEditor = Assert.IsType<ImageEditor>(imageProperty.GetEditor(typeof(UITypeEditor)));

        InvokeChooseImage(pictureBox, actions, context =>
        {
            imageEditor.PaintValue(new PaintValueEventArgs(context, candidate, previewGraphics, new Rectangle(Point.Empty, preview.Size)));
            Assert.Equal(Color.Red.ToArgb(), preview.GetPixel(2, 2).ToArgb());
            Assert.Same(original, pictureBox.Image);
            return original;
        });

        Assert.Same(original, pictureBox.Image);
        Assert.Equal(originalSize, pictureBox.Size);
        if (original is not null)
        {
            Assert.Equal(Color.Blue.ToArgb(), original.GetPixel(2, 2).ToArgb());
        }

        Assert.Equal(Color.Red.ToArgb(), candidate.GetPixel(2, 2).ToArgb());
        Assert.Empty(changes);
    }

    // Scenario: When the designer host refuses checkout, accepting a candidate neither changes the current image nor reports a change.
    [WinFormsFact]
    public void ChooseImage_HostCancelsCheckoutWithoutCommittingImage()
    {
        using Bitmap original = new(12, 8);
        using Bitmap replacement = new(6, 4);
        using (DesignSurface surface = new(typeof(DesignerRoot)))
        {
            var (pictureBox, _, actions) = CreateSelectedPictureBox(surface);
            pictureBox.Image = original;
            var changeService = Assert.IsAssignableFrom<IComponentChangeService>(surface.GetService(typeof(IComponentChangeService)));
            List<ComponentChangedEventArgs> changes = RecordChanges(surface, pictureBox);
            int checkoutRequests = 0;
            changeService.ComponentChanging += (_, e) =>
            {
                if (ReferenceEquals(e.Component, pictureBox))
                {
                    Assert.Equal(nameof(PictureBox.Image), e.Member?.Name);
                    checkoutRequests++;
                    throw CheckoutException.Canceled;
                }
            };

            InvokeChooseImage(pictureBox, actions, _ => replacement);

            Assert.Equal(1, checkoutRequests);
            Assert.Same(original, pictureBox.Image);
            Assert.Empty(changes);
        }

        Assert.Equal(new Size(12, 8), original.Size);
        Assert.Equal(new Size(6, 4), replacement.Size);
    }

    private static (PictureBox PictureBox, PictureBoxDesigner Designer, PictureBoxActionList Actions) CreateSelectedPictureBox(
        DesignSurface surface)
    {
        var host = Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
        var pictureBox = Assert.IsType<PictureBox>(host.CreateComponent(typeof(PictureBox)));
        var designer = Assert.IsType<PictureBoxDesigner>(host.GetDesigner(pictureBox));
        var selection = Assert.IsAssignableFrom<ISelectionService>(surface.GetService(typeof(ISelectionService)));
        selection.SetSelectedComponents(new[] { pictureBox }, SelectionTypes.Replace);
        var actions = Assert.IsType<PictureBoxActionList>(Assert.Single(designer.ActionLists));
        Assert.Same(pictureBox, selection.PrimarySelection);
        Assert.Same(pictureBox, actions.Component);
        return (pictureBox, designer, actions);
    }

    private static List<ComponentChangedEventArgs> RecordChanges(
        DesignSurface surface,
        PictureBox pictureBox,
        string? propertyName = null)
    {
        var service = Assert.IsAssignableFrom<IComponentChangeService>(surface.GetService(typeof(IComponentChangeService)));
        List<ComponentChangedEventArgs> changes = [];
        service.ComponentChanged += (_, e) =>
        {
            if (ReferenceEquals(e.Component, pictureBox) && (propertyName is null || e.Member?.Name == propertyName))
            {
                changes.Add(e);
            }
        };

        return changes;
    }

    private static void InvokeChooseImage(
        PictureBox pictureBox,
        PictureBoxActionList actions,
        Func<ITypeDescriptorContext, Image?> edit)
    {
        Image? currentImage = pictureBox.Image;
        Mock<UITypeEditor> editor = new(MockBehavior.Strict);
        editor.Setup(e => e.EditValue(It.IsAny<ITypeDescriptorContext>(), It.IsAny<IServiceProvider>(), currentImage))
            .Returns((ITypeDescriptorContext context, IServiceProvider services, object? _) =>
            {
                Assert.Same(pictureBox, context.Instance);
                Assert.Equal(nameof(PictureBox.Image), context.PropertyDescriptor?.Name);
                Assert.IsAssignableFrom<IWindowsFormsEditorService>(services.GetService(typeof(IWindowsFormsEditorService)));
                return edit(context);
            });

        ImageEditorProvider provider = new(TypeDescriptor.GetProvider(pictureBox), editor.Object);
        TypeDescriptor.AddProvider(provider, pictureBox);
        try
        {
            TypeDescriptor.Refresh(pictureBox);
            PropertyDescriptor imageProperty = TypeDescriptor.GetProperties(pictureBox)[nameof(PictureBox.Image)]!;
            Assert.Same(editor.Object, imageProperty.GetEditor(typeof(UITypeEditor)));

            var chooseImage = Assert.Single(actions.GetSortedActionItems().OfType<DesignerActionMethodItem>());
            chooseImage.Invoke();
            editor.Verify(e => e.EditValue(It.IsAny<ITypeDescriptorContext>(), It.IsAny<IServiceProvider>(), currentImage), Times.Once);
        }
        finally
        {
            TypeDescriptor.RemoveProvider(provider, pictureBox);
            TypeDescriptor.Refresh(pictureBox);
        }
    }

    /// <summary>
    ///  Hosts the PictureBox without installing a document designer that reads the clipboard on activation.
    /// </summary>
    [Designer(typeof(DesignerRootDesigner), typeof(IRootDesigner))]
    private sealed class DesignerRoot : Component;

    /// <summary>
    ///  Supplies a minimal designer root without a window or document commands.
    /// </summary>
    private sealed class DesignerRootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    /// <summary>
    ///  Substitutes the modal editor on one component without changing how its properties are set.
    /// </summary>
    private sealed class ImageEditorProvider(TypeDescriptionProvider parent, UITypeEditor editor) : TypeDescriptionProvider(parent)
    {
        /// <inheritdoc/>
        public override ICustomTypeDescriptor? GetTypeDescriptor(Type objectType, object? instance)
            => new ImageEditorTypeDescriptor(base.GetTypeDescriptor(objectType, instance), editor);
    }

    /// <summary>
    ///  Replaces only the Image property descriptor, leaving the other designer properties intact.
    /// </summary>
    private sealed class ImageEditorTypeDescriptor(ICustomTypeDescriptor? parent, UITypeEditor editor) : CustomTypeDescriptor(parent)
    {
        /// <inheritdoc/>
        public override PropertyDescriptorCollection GetProperties() => GetProperties(attributes: null);

        /// <inheritdoc/>
        public override PropertyDescriptorCollection GetProperties(Attribute[]? attributes)
            => new([.. base.GetProperties(attributes).Cast<PropertyDescriptor>().Select(property =>
                property.Name == nameof(PictureBox.Image) ? new ImageEditorProperty(property, editor) : property)]);
    }

    /// <summary>
    ///  Keeps the real descriptor's change notifications and replaces only its UI type editor.
    /// </summary>
    private sealed class ImageEditorProperty : PropertyDescriptor
    {
        private readonly PropertyDescriptor _property;
        private readonly UITypeEditor _editor;

        public ImageEditorProperty(PropertyDescriptor property, UITypeEditor editor) : base(property)
        {
            _property = property;
            _editor = editor;
        }

        /// <inheritdoc/>
        public override Type ComponentType => _property.ComponentType;

        /// <inheritdoc/>
        public override bool IsReadOnly => _property.IsReadOnly;

        /// <inheritdoc/>
        public override Type PropertyType => _property.PropertyType;

        /// <inheritdoc/>
        public override bool CanResetValue(object component) => _property.CanResetValue(component);

        /// <inheritdoc/>
        public override object? GetEditor(Type editorBaseType)
            => editorBaseType == typeof(UITypeEditor) ? _editor : _property.GetEditor(editorBaseType);

        /// <inheritdoc/>
        public override object? GetValue(object? component) => _property.GetValue(component);

        /// <inheritdoc/>
        public override void ResetValue(object component) => _property.ResetValue(component);

        /// <inheritdoc/>
        public override void SetValue(object? component, object? value) => _property.SetValue(component, value);

        /// <inheritdoc/>
        public override bool ShouldSerializeValue(object component) => _property.ShouldSerializeValue(component);
    }
}
