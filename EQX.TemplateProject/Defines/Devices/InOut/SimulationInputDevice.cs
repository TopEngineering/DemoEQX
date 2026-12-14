#if SIMULATION
using EQX.Core.InOut;
using EQX.InOut;

namespace EQX.TemplateProject.Defines
{
    public sealed class SimulationInputDevice : SimulationInputDevice_ClientMMF<EInput>, IDInputDevice
    {
        private readonly IDOutputDevice _outputs;
        private bool _externalInputs;

        public SimulationInputDevice(IDOutputDevice outputs) => _outputs = outputs;

        public override bool Connect()
        {
            _externalInputs = base.Connect();
            IsConnected = true;
            return true;
        }

        bool IDInputDevice.this[int index] => IsConnected && ActualGetInput(index % MaxPin);

        protected override bool ActualGetInput(int index)
        {
            return (EInput)index switch
            {
                EInput.INPUT_TRAY_DETECT or EInput.OUTPUT_TRAY_DETECT
                    or EInput.DOOR_SENSOR or EInput.MAIN_AIR or EInput.POWER_MC_ON
                    => !_externalInputs || base.ActualGetInput(index),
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
