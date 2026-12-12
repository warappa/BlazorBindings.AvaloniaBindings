

namespace BlazorBindings.AvaloniaBindings.Elements
{
    public static partial class CanvasExtensions
    {
        /// <summary>
        /// Defines the Left, Top, Right and Bottom attached property.
        /// </summary>
        public static TElement Canvas_All<TElement>(this TElement element, Thickness thickness) where TElement : AvaloniaObject
        {
            element.Canvas_Left(thickness.Left)
                .Canvas_Top(thickness.Top)
                .Canvas_Right(thickness.Right)
                .Canvas_Bottom(thickness.Bottom);
        
            return element;
        }

        /// <summary>
        /// Defines the Left, Top, Right and Bottom attached property.
        /// </summary>
        public static TElement Canvas_All<TElement>(this TElement element, double left, double top, double right, double bottom) where TElement : AvaloniaObject
        {
            element.Canvas_Left(left)
                .Canvas_Top(top)
                .Canvas_Right(right)
                .Canvas_Bottom(bottom);

            return element;
        }
    }
}
