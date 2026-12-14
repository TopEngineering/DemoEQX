using CommunityToolkit.Mvvm.ComponentModel;
using EQX.Core.Vision;
using System.Globalization;
using System.Windows.Media.Imaging;

namespace EQX.TemplateProject.Defines.Vision
{
    public class VisionAlignResult : ObservableObject
    {
        private double x;
        private double y;
        private double t;
        private EVisionJudge judge = EVisionJudge.NG;
        private string ngMessage = string.Empty;
        private string imageName = string.Empty;
        private BitmapSource? previewImage;
        private double previewX;
        private double previewY;
        private double previewT;
        private EVisionJudge previewJudge = EVisionJudge.NG;
        private string previewImageName = string.Empty;
        private bool hasPreview;

        public double X { get => x; set => SetProperty(ref x, value); }
        public double Y { get => y; set => SetProperty(ref y, value); }
        public double T { get => t; set => SetProperty(ref t, value); }

        public EVisionJudge Judge
        {
            get => judge;
            set
            {
                if (SetProperty(ref judge, value))
                {
                    OnPropertyChanged(nameof(JudgeText));
                    OnPropertyChanged(nameof(IsOK));
                }
            }
        }

        public string NGMessage { get => ngMessage; set => SetProperty(ref ngMessage, value); }
        public string ImageName { get => imageName; set => SetProperty(ref imageName, value); }
        public string JudgeText => IsOK ? "OK" : "NG";
        public bool IsOK => Judge == EVisionJudge.OK;

        public BitmapSource? PreviewImage { get => previewImage; private set => SetProperty(ref previewImage, value); }

        public double PreviewX
        {
            get => previewX;
            private set
            {
                if (SetProperty(ref previewX, value))
                    OnPropertyChanged(nameof(PreviewXText));
            }
        }

        public double PreviewY
        {
            get => previewY;
            private set
            {
                if (SetProperty(ref previewY, value))
                    OnPropertyChanged(nameof(PreviewYText));
            }
        }

        public double PreviewT
        {
            get => previewT;
            private set
            {
                if (SetProperty(ref previewT, value))
                    OnPropertyChanged(nameof(PreviewTText));
            }
        }

        public EVisionJudge PreviewJudge
        {
            get => previewJudge;
            private set
            {
                if (SetProperty(ref previewJudge, value))
                {
                    OnPropertyChanged(nameof(PreviewJudgeText));
                    OnPropertyChanged(nameof(PreviewIsOK));
                }
            }
        }

        public string PreviewImageName { get => previewImageName; private set => SetProperty(ref previewImageName, value); }
        public bool HasPreview { get => hasPreview; private set => SetProperty(ref hasPreview, value); }
        public string PreviewJudgeText => PreviewIsOK ? "OK" : "NG";
        public bool PreviewIsOK => PreviewJudge == EVisionJudge.OK;
        public string PreviewXText => PreviewX.ToString("+0.000;-0.000;0.000", CultureInfo.InvariantCulture);
        public string PreviewYText => PreviewY.ToString("+0.000;-0.000;0.000", CultureInfo.InvariantCulture);
        public string PreviewTText => $"{PreviewT.ToString("+0.000;-0.000;0.000", CultureInfo.InvariantCulture)}°";

        public void UpdatePreview(BitmapSource? image, double offsetX, double offsetY, double offsetT, EVisionJudge resultJudge, string? imageFileName = null)
        {
            PreviewImage = image;
            PreviewX = offsetX;
            PreviewY = offsetY;
            PreviewT = offsetT;
            PreviewJudge = resultJudge;
            PreviewImageName = imageFileName ?? string.Empty;
            HasPreview = image != null;
        }

        public void Reset()
        {
            X = Y = T = 0;
            Judge = EVisionJudge.NG;
            NGMessage = ImageName = string.Empty;
        }
    }
}
