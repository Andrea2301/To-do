using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace DoItNow.Localization
{
    /// <summary>
    /// Acceso a traducciones desde C# y propiedades adjuntas para XAML.
    /// En XAML: <c>loc:Loc.Tr="Agenda del día"</c> en vez de <c>Text="Agenda del día"</c>.
    /// El valor original en español actúa como clave y se actualiza al cambiar de idioma.
    /// </summary>
    public static class Loc
    {
        private static readonly List<WeakReference<DependencyObject>> Targets = new();

        public static string T(string source) => LocalizationService.Translate(source);

        public static string F(string source, params object?[] args) =>
            string.Format(LocalizationService.Translate(source), args);

        #region Tr (TextBlock.Text / Run.Text)

        public static readonly DependencyProperty TrProperty = DependencyProperty.RegisterAttached(
            "Tr", typeof(string), typeof(Loc), new PropertyMetadata(null, OnLocalizedChanged));

        public static void SetTr(DependencyObject element, string value) => element.SetValue(TrProperty, value);
        public static string GetTr(DependencyObject element) => (string)element.GetValue(TrProperty);

        #endregion

        #region Title (Window.Title)

        public static readonly DependencyProperty TitleProperty = DependencyProperty.RegisterAttached(
            "Title", typeof(string), typeof(Loc), new PropertyMetadata(null, OnLocalizedChanged));

        public static void SetTitle(DependencyObject element, string value) => element.SetValue(TitleProperty, value);
        public static string GetTitle(DependencyObject element) => (string)element.GetValue(TitleProperty);

        #endregion

        #region Tip (FrameworkElement.ToolTip)

        public static readonly DependencyProperty TipProperty = DependencyProperty.RegisterAttached(
            "Tip", typeof(string), typeof(Loc), new PropertyMetadata(null, OnLocalizedChanged));

        public static void SetTip(DependencyObject element, string value) => element.SetValue(TipProperty, value);
        public static string GetTip(DependencyObject element) => (string)element.GetValue(TipProperty);

        #endregion

        #region Content (ContentControl.Content cuando es texto)

        public static readonly DependencyProperty ContentProperty = DependencyProperty.RegisterAttached(
            "Content", typeof(string), typeof(Loc), new PropertyMetadata(null, OnLocalizedChanged));

        public static void SetContent(DependencyObject element, string value) => element.SetValue(ContentProperty, value);
        public static string GetContent(DependencyObject element) => (string)element.GetValue(ContentProperty);

        #endregion

        private static void OnLocalizedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            Register(d);
            Apply(d);
        }

        private static void Register(DependencyObject target)
        {
            for (var i = 0; i < Targets.Count; i++)
            {
                if (Targets[i].TryGetTarget(out var existing) && ReferenceEquals(existing, target))
                    return;
            }

            Targets.Add(new WeakReference<DependencyObject>(target));
        }

        private static void Apply(DependencyObject d)
        {
            var tr = GetTr(d);
            if (tr != null)
            {
                switch (d)
                {
                    case TextBlock textBlock:
                        textBlock.Text = LocalizationService.Translate(tr);
                        break;
                    case Run run:
                        run.Text = LocalizationService.Translate(tr);
                        break;
                }
            }

            var title = GetTitle(d);
            if (title != null && d is Window window)
                window.Title = LocalizationService.Translate(title);

            var tip = GetTip(d);
            if (tip != null && d is FrameworkElement element)
                element.ToolTip = LocalizationService.Translate(tip);

            var content = GetContent(d);
            if (content != null && d is ContentControl control && control.Content is null or string)
                control.Content = LocalizationService.Translate(content);
        }

        /// <summary>Reaplica las traducciones visibles tras cambiar de idioma.</summary>
        internal static void RefreshAll()
        {
            for (var i = Targets.Count - 1; i >= 0; i--)
            {
                if (Targets[i].TryGetTarget(out var target))
                    Apply(target);
                else
                    Targets.RemoveAt(i);
            }
        }
    }
}
