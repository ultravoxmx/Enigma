using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Enigma.Core
{
    public enum SysCall
    {
        GetProcessCount,
        GetProcessPID,
        GetProcessName,
        GetProcessState,
        KillProcess,
        SetDesktop
    }
}
