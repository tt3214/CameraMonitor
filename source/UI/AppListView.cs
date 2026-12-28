using System.Drawing;
using System.Windows.Forms;
using WUH.Shared;

namespace CameraMonitor.UI
{
    /// <summary>The design-system list, plus a red badge in the status column for apps using a device now.</summary>
    internal sealed class AppListView : ListView
    {
        public const int StatusColumn = 1;
        private static readonly Color Badge = Color.FromArgb(0xB9, 0x1C, 0x1C);
        private readonly Theme _theme;
        private readonly Font _bold;

        public AppListView(Theme theme, Font baseFont)
        {
            _theme = theme;
            _bold = new Font(baseFont, FontStyle.Bold);
            View = View.Details;
            FullRowSelect = true;
            HideSelection = false;
            MultiSelect = false;
            BorderStyle = BorderStyle.FixedSingle;
            HeaderStyle = ColumnHeaderStyle.Nonclickable;
            BackColor = theme.InputBackground;
            ForeColor = theme.Text;
            OwnerDraw = true;
            DoubleBuffered = true;
        }

        private const TextFormatFlags Flags = TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;

        protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e)
        {
            using (var bg = new SolidBrush(_theme.Surface)) e.Graphics.FillRectangle(bg, e.Bounds);
            using (var line = new Pen(_theme.Border)) e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, _bold, Rectangle.Inflate(e.Bounds, -6, 0), _theme.Text, Flags);
        }

        protected override void OnDrawItem(DrawListViewItemEventArgs e) { }

        protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e)
        {
            var selected = e.Item.Selected;
            using (var bg = new SolidBrush(selected ? _theme.Primary : _theme.InputBackground)) e.Graphics.FillRectangle(bg, e.Bounds);
            var color = selected ? _theme.OnPrimary : (e.ColumnIndex == 0 ? _theme.Text : _theme.MutedText);
            var text = e.SubItem.Text;
            if (e.ColumnIndex == StatusColumn && text == "IN USE")
            {
                var size = TextRenderer.MeasureText(text, _bold);
                var box = new Rectangle(e.Bounds.X + 4, e.Bounds.Y + 1, System.Math.Min(size.Width + 8, e.Bounds.Width - 6), e.Bounds.Height - 2);
                using (var red = new SolidBrush(Badge)) e.Graphics.FillRectangle(red, box);
                TextRenderer.DrawText(e.Graphics, text, _bold, box, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }
            TextRenderer.DrawText(e.Graphics, text, Font, Rectangle.Inflate(e.Bounds, -6, 0), color, Flags);
        }
    }
}
