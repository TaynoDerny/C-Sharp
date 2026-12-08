using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace DiceGame
{
    public class DiceControl : Border
    {
        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register(nameof(Value), typeof(int), typeof(DiceControl),
                new PropertyMetadata(1, OnValueChanged));

        private readonly Ellipse[] _pips = new Ellipse[9];

        public int Value
        {
            get => (int)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        public DiceControl()
        {
            Width = 96;
            Height = 96;
            CornerRadius = new CornerRadius(14);
            Background = Brushes.White;
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x33, 0x33, 0x33));
            BorderThickness = new Thickness(3);
            Margin = new Thickness(8);

            var grid = new Grid();
            for (int i = 0; i < 3; i++)
            {
                grid.RowDefinitions.Add(new RowDefinition());
                grid.ColumnDefinitions.Add(new ColumnDefinition());
            }

            for (int i = 0; i < 9; i++)
            {
                var pip = new Ellipse
                {
                    Fill = new SolidColorBrush(Color.FromRgb(0xD3, 0x2F, 0x2F)),
                    Width = 16,
                    Height = 16,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Visibility = Visibility.Collapsed
                };
                Grid.SetRow(pip, i / 3);
                Grid.SetColumn(pip, i % 3);
                grid.Children.Add(pip);
                _pips[i] = pip;
            }

            Child = grid;
            UpdatePips();
        }

        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((DiceControl)d).UpdatePips();
        }

        private void UpdatePips()
        {
            bool[] pattern = Value switch
            {
                1 => new[] { false, false, false, false, true, false, false, false, false },
                2 => new[] { true, false, false, false, false, false, false, false, true },
                3 => new[] { true, false, false, false, true, false, false, false, true },
                4 => new[] { true, false, true, false, false, false, true, false, true },
                5 => new[] { true, false, true, false, true, false, true, false, true },
                6 => new[] { true, false, true, true, false, true, true, false, true },
                _ => new bool[9]
            };

            for (int i = 0; i < 9; i++)
            {
                _pips[i].Visibility = pattern[i] ? Visibility.Visible : Visibility.Collapsed;
            }
        }
    }
}
