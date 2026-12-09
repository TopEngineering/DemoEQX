using CommunityToolkit.Mvvm.ComponentModel;
using EQX.Core.Vision;

namespace EQX.TemplateProject.Defines.Vision
{
    public class CVisionAlignResults : ObservableObject
    {
        private int totalOkCount;
        private int totalNgCount;

        public VisionAlignResult VisionAlignResult1 { get; } = new();
        public VisionAlignResult VisionAlignResult2 { get; } = new();

        public int TotalOkCount
        {
            get => totalOkCount;
            private set => SetProperty(ref totalOkCount, value);
        }

        public int TotalNgCount
        {
            get => totalNgCount;
            private set => SetProperty(ref totalNgCount, value);
        }

        public void Reset()
        {
            VisionAlignResult1.Reset();
            VisionAlignResult2.Reset();
        }

        public void RecordJudge(EVisionJudge judge)
        {
            if (judge == EVisionJudge.OK)
                TotalOkCount++;
            else
                TotalNgCount++;
        }

        public void ResetCounts()
        {
            TotalOkCount = 0;
            TotalNgCount = 0;
        }
    }
}
