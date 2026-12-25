namespace Orpheus;

public partial class VideoClock : UserControl
{
    int displayedMinute = -1;

    public VideoClock()
    {
        InitializeComponent();
        for (int i = 0; i < 12; i++)
        {
            var diameter = i % 3 == 0 ? 4 : 2;
            var dot = new System.Windows.Shapes.Ellipse
            {
                Width = diameter, Height = diameter,
                Fill = Brushes.White, Opacity = i % 3 == 0 ? 1 : .8
            };
            double angle = i * Math.PI / 6;
            Canvas.SetLeft(dot, 38 + 25 * Math.Sin(angle) - diameter / 2);
            Canvas.SetTop(dot, 38 - 25 * Math.Cos(angle) - diameter / 2);
            Face.Children.Add(dot);
        }
    }

    public void UpdateTime()
    {
        var time = DateTime.Now;
        int minute = time.Hour * 60 + time.Minute;
        if (minute == displayedMinute) return;
        displayedMinute = minute;
        HourHand.Angle = minute % 720 * .5;
        MinuteHand.Angle = time.Minute * 6;
        AutomationProperties.SetName(this, "Local time " + time.ToShortTimeString());
    }
}
