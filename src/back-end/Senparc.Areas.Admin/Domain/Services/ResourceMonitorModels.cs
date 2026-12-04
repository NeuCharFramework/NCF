/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: ResourceMonitorModels.cs
    File description: Related implementation.

    Change description: v0.12.0 Updated module behavior and related support.

    Created by: Senparc - 20260926

    Modified by: Senparc - 20261103
    Change description: v0.12.15 Admin home resource monitor - per-Web-process CPU/memory lines + nonlinear 24h time-axis chart

    Modified by: Senparc - 20261119
    Change description: v0.12.29 Localized administration, chat, and workflow surfaces

----------------------------------------------------------------*/

using System.Collections.Generic;

namespace Senparc.Areas.Admin.Domain.Services
{
    /// <summary>
    /// Represents the Resource Monitor Point.
    /// </summary>
    public sealed class ResourceMonitorPoint
    {
        /// Gets or sets the t.
        public long T { get; set; }
        /// Gets or sets the cpu.
        public double? Cpu { get; set; }
        /// Gets or sets the pcpu.
        public double? Pcpu { get; set; }
        /// Gets or sets the mem.
        public double? Mem { get; set; }
        /// Gets or sets the pmem.
        public double? Pmem { get; set; }
        /// Gets or sets the rx.
        public double? Rx { get; set; }
        /// Gets or sets the tx.
        public double? Tx { get; set; }
    }

    /// <summary>
    /// Represents the Resource Monitor Window.
    /// </summary>
    public sealed class ResourceMonitorWindow
    {
        /// Gets or sets the key.
        public string Key { get; set; } = string.Empty;
        /// Gets or sets the resolution seconds.
        public int ResolutionSeconds { get; set; }
        /// Gets or sets the points.
        public List<ResourceMonitorPoint> Points { get; set; } = new();
    }

    /// <summary>
    /// GetResourceMonitor interfaceresponse。
    /// </summary>
    public sealed class ResourceMonitorData
    {
        /// Gets or sets the now.
        public long Now { get; set; }
        /// Gets or sets the sample interval seconds.
        public int SampleIntervalSeconds { get; set; }
        /// Gets or sets the windows.
        public List<ResourceMonitorWindow> Windows { get; set; } = new();
    }
}
