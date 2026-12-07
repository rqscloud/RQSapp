using System.Windows;
using System.Windows.Controls;
using RQSapp.Core.Studies;

namespace RQSapp.Views;

public class CatalogTemplateSelector : DataTemplateSelector
{
    public DataTemplate? InstrumentTemplate { get; set; }
    public DataTemplate? CorrectiveActionTemplate { get; set; }

    public override DataTemplate? SelectTemplate(object? item, DependencyObject container)
    {
        return item switch
        {
            InstrumentStudy => InstrumentTemplate,
            CorrectiveActionStudy => CorrectiveActionTemplate,
            _ => base.SelectTemplate(item, container)
        };
    }
}