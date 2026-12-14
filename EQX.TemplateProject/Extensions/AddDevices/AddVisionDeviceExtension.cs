using EQX.Core.Vision;
using EQX.Core.Vision.Algorithms;
using EQX.Core.Vision.Grabber;
using EQX.TemplateProject.Defines.Vision;
using EQX.TemplateProject.Recipe;
using EQX.TemplateProject.Services;
using EQX.Vision.Algorithms;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace EQX.TemplateProject.Extensions;

public static class AddVisionDeviceExtension
{
    public static IHostBuilder AddVisionDevices(this IHostBuilder hostBuilder)
    {
        hostBuilder.ConfigureServices((_, services) =>
            services.AddSingleton(provider => new VisionInspection(
                provider.GetRequiredService<IVisionFlowRepository>(),
                provider.GetRequiredService<RecipeSelector>(),
                provider.GetRequiredService<IConfiguration>(),
                provider.GetRequiredService<CVisionAlignResults>(),
#if SIMULATION
                flow =>
                {
                    var grab = flow.VisionTools.OfType<GrabTool>().FirstOrDefault()
                        ?? throw new InvalidOperationException($"Flow '{flow.Name}' has no GrabTool.");
                    var camera = new SimulationImageCamera(grab) { Name = flow.Name };
                    camera.Connect();
                    return camera;
                },
                result => result.Judge = EVisionJudge.OK
#else
                flow => flow.VisionTools.OfType<GrabTool>().FirstOrDefault()?.Camera
                    ?? provider.GetService<ICamera>()
#endif
            )));
        return hostBuilder;
    }
}
