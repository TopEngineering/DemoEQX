using EQX.Core.Recipe;
using EQX.Core.Units;

namespace EQX.TemplateProject.Recipe
{
    public class VisionRecipe : RecipeBase
    {
        private double underCameraExposureTime = 5000;
        private int underVisionLightLevel = 100;
        private double underVisionPixelSize = 5;
        private int retryCount = 2;
        private uint lightComport = 3;
        [SingleRecipeDescription(Description = "Under Camera Exposure Time", Unit = Unit.MicroSecond)]
        [SingleRecipeMinMax(Min = 0, Max = 30000)]
        public double UnderCamera_ExposureTime
        {
            get => underCameraExposureTime;
            set
            {
                if (!double.IsFinite(value) || value < 0 || value > 30000)
                    throw new ArgumentOutOfRangeException(nameof(value), "Exposure Time: 0–30000 µs.");
                SetRecipe(ref underCameraExposureTime, value);
            }
        }

        [SingleRecipeDescription(Description = "Under Vision Light Level", Unit = "level")]
        [SingleRecipeMinMax(Min = 0, Max = 255)]
        public int UnderVision_LightLevel
        {
            get => underVisionLightLevel;
            set
            {
                if (value < 0 || value > 255)
                    throw new ArgumentOutOfRangeException(nameof(value), "Light Value: 0–255.");
                SetRecipe(ref underVisionLightLevel, value);
            }
        }

        [SingleRecipeDescription(Description = "Under Vision Pixel Size", Unit = Unit.Micrometer)]
        [SingleRecipeMinMax(Min = 0, Max = 50)]
        public double UnderVision_PixelSize
        {
            get => underVisionPixelSize;
            set => SetRecipe(ref underVisionPixelSize, value);
        }

        [SingleRecipeDescription(Description = "Vision Retry Count", Unit = "times")]
        [SingleRecipeMinMax(Min = 0, Max = 10)]
        public int RetryCount
        {
            get => retryCount;
            set => SetRecipe(ref retryCount, value);
        }

        [SingleRecipeDescription(Description = "Light Controller COM Port", Unit = "COM")]
        [SingleRecipeMinMax(Min = 0, Max = 20)]
        public uint LightComport
        {
            get => lightComport;
            set => SetRecipe(ref lightComport, value);
        }

    }
}
