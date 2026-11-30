#if SIMULATION
using EQX.Core.InOut;
using EQX.InOut;

namespace EQX.TemplateProject.Defines
{
    public sealed class SimulationInputDevice : SimulationInputDevice_ClientMMF<EInput>, IDInputDevice
    {
        private readonly IDOutputDevice _outputs;

        public SimulationInputDevice(IDOutputDevice outputs) => _outputs = outputs;

        bool IDInputDevice.this[int index] => ActualGetInput(index % MaxPin);

        protected override bool ActualGetInput(int index)
        {
            return (EInput)index switch
            {
                EInput.CYLINDER1_UP => _outputs[(int)EOutput.CYLINDER1_UP],
                EInput.CYLINDER1_DOWN => _outputs[(int)EOutput.CYLINDER1_DOWN],
                EInput.CYLINDER2_UP => _outputs[(int)EOutput.CYLINDER2_UP],
                EInput.CYLINDER2_DOWN => _outputs[(int)EOutput.CYLINDER2_DOWN],
                EInput.VACUUM1_ON => _outputs[(int)EOutput.VACUUM1_ON],
                EInput.VACUUM1_BLOW => _outputs[(int)EOutput.VACUUM1_BLOW],
                EInput.VACUUM2_ON => _outputs[(int)EOutput.VACUUM2_ON],
                EInput.VACUUM2_BLOW => _outputs[(int)EOutput.VACUUM2_BLOW],
                _ => base.ActualGetInput(index)
            };
        }
    }
}
#endif
