using SwiftTrans.SwiftMT103.Model;
using System;
using System.Collections.Generic;
using System.Text;

namespace SwiftTrans.SwiftMT103.Service.Interfaces
{
    public interface ISwiftMt103Parser
    {
        SwiftMT103Data Parse(string swift);
    }
}
