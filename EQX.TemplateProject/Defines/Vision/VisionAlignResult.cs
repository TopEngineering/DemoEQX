using CommunityToolkit.Mvvm.ComponentModel;
using EQX.Core.Vision;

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

        public void Reset()
        {
            X = Y = T = 0;
            Judge = EVisionJudge.NG;
            NGMessage = ImageName = string.Empty;
        }
    }
}
