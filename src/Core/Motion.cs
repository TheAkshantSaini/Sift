using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Sift.Core
{
    /// <summary>
    /// Lightweight GPU-composited animations using ONLY Opacity and Transform
    /// with cubic-bezier(0.22, 1, 0.36, 1) easing. Zero layout-thrashing animations.
    /// </summary>
    public static class Motion
    {
        public static readonly KeySpline EaseOutExpoSpline = CreateFrozenSpline(0.22, 1.0, 0.36, 1.0);
        public const double FastMs = 150;
        public const double StandardMs = 190;

        private static KeySpline CreateFrozenSpline(double x1, double y1, double x2, double y2)
        {
            var ks = new KeySpline(x1, y1, x2, y2);
            ks.Freeze();
            return ks;
        }

        private static void EnsureTransforms(UIElement el, out ScaleTransform scale, out TranslateTransform translate)
        {
            if (el.RenderTransform is TransformGroup grp &&
                grp.Children.Count >= 2 &&
                grp.Children[0] is ScaleTransform s &&
                grp.Children[1] is TranslateTransform t)
            {
                scale = s;
                translate = t;
                return;
            }

            scale = new ScaleTransform(1.0, 1.0);
            translate = new TranslateTransform(0.0, 0.0);
            var group = new TransformGroup();
            group.Children.Add(scale);
            group.Children.Add(translate);
            el.RenderTransformOrigin = new Point(0.5, 0.5);
            el.RenderTransform = group;
        }

        private static DoubleAnimationUsingKeyFrames MakeSplineAnim(double from, double to, double durationMs)
        {
            var anim = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.HoldEnd };
            anim.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            anim.KeyFrames.Add(new SplineDoubleKeyFrame(
                to,
                KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs)),
                EaseOutExpoSpline));
            return anim;
        }

        public static void SlideFadeIn(UIElement el, double fromX = 0, double fromY = 8, double durationMs = StandardMs)
        {
            if (el == null) return;
            EnsureTransforms(el, out var scale, out var translate);

            scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            scale.ScaleX = 1.0;
            scale.ScaleY = 1.0;

            el.BeginAnimation(UIElement.OpacityProperty, MakeSplineAnim(0.0, 1.0, durationMs), HandoffBehavior.SnapshotAndReplace);
            if (Math.Abs(fromX) > 0.01)
                translate.BeginAnimation(TranslateTransform.XProperty, MakeSplineAnim(fromX, 0.0, durationMs), HandoffBehavior.SnapshotAndReplace);
            else
                translate.BeginAnimation(TranslateTransform.XProperty, null);

            if (Math.Abs(fromY) > 0.01)
                translate.BeginAnimation(TranslateTransform.YProperty, MakeSplineAnim(fromY, 0.0, durationMs), HandoffBehavior.SnapshotAndReplace);
            else
                translate.BeginAnimation(TranslateTransform.YProperty, null);
        }

        public static void ScaleFadeIn(UIElement el, double fromScale = 0.96, double fromY = -6, double durationMs = FastMs)
        {
            if (el == null) return;
            EnsureTransforms(el, out var scale, out var translate);

            el.BeginAnimation(UIElement.OpacityProperty, MakeSplineAnim(0.0, 1.0, durationMs), HandoffBehavior.SnapshotAndReplace);
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, MakeSplineAnim(fromScale, 1.0, durationMs), HandoffBehavior.SnapshotAndReplace);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, MakeSplineAnim(fromScale, 1.0, durationMs), HandoffBehavior.SnapshotAndReplace);

            if (Math.Abs(fromY) > 0.01)
                translate.BeginAnimation(TranslateTransform.YProperty, MakeSplineAnim(fromY, 0.0, durationMs), HandoffBehavior.SnapshotAndReplace);
        }

        public static void FadeIn(UIElement el, double durationMs = FastMs)
        {
            if (el == null) return;
            el.BeginAnimation(UIElement.OpacityProperty, MakeSplineAnim(0.0, 1.0, durationMs), HandoffBehavior.SnapshotAndReplace);
        }
    }
}
