/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: NeuCharPivotLoopTaskHostedService.cs
    File description: Related implementation.

    Created by: Senparc - 20260809

    Modified by: Senparc - 20260813
    Change description: v0.5.0 Updated module behavior and related support.

    Modified by: Senparc - 20260829
    Change description: v0.7.0 Updated module behavior and related support.

    Modified by: Senparc - 20261119
    Change description: v0.12.29 Localized administration, chat, and workflow surfaces

    Modified by: Senparc - 20261127
    Change description: v0.12.30 Added StartChatToolTask for admin-driven chat-tool runs with async task monitoring

    Modified by: Senparc - 20261129
    Change description: v1.0.0-preview.1 fix: align NeuChar dynamic API routes

----------------------------------------------------------------*/

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Senparc.Areas.Admin.Domain.Models.DatabaseModel;
using Senparc.Ncf.Core.Enums;
using Senparc.Ncf.Core.MultiTenant;
using Senparc.Ncf.Shared.Abstractions.NeuBell;
using Senparc.Xncf.NeuCharWorkflow.Abstractions.Workflow;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Senparc.Areas.Admin.Domain.Services;

public sealed class NeuCharPivotNeuBellProvider : INeuBellProvider
{
    public const string ProviderName = "neucharpivot.loop";
    private const int Capacity = 30;
    private readonly ConcurrentQueue<NeuBellItem> _items = new();

    public string ProviderId => ProviderName;
    public string ModuleUid => Register.ModuleUid;

    /// <summary>
    /// Adds a bounded success/failure notification for a completed loop task.
    /// </summary>
    /// <param name="taskId">The loop-task identifier.</param>
    /// <param name="functionName">The executed Function name.</param>
    /// <param name="succeeded">Whether execution succeeded.</param>
    /// <param name="completedAt">The completion timestamp.</param>
    public void AddResult(int taskId, string functionName, bool succeeded, DateTimeOffset completedAt)
    {
        _items.Enqueue(new NeuBellItem(
            $"loop-{taskId}-{completedAt.ToUnixTimeMilliseconds()}",
            succeeded ? "Loop Task 执行成功" : "Loop Task 执行失败",
            functionName,
            1,
            succeeded ? "success" : "danger",
            "/Admin/NeuCharPivot/Aggregate",
            completedAt));
        while (_items.Count > Capacity && _items.TryDequeue(out _)) { }
    }

    /// <summary>
    /// Removes all queued loop-task notifications.
    /// </summary>
    /// <returns>The number of notifications removed.</returns>
    public int ConsumeAll()
    {
        var count = 0;
        while (_items.TryDequeue(out _))
        {
            count++;
        }
        return count;
    }

    /// <summary>
    /// Returns the current loop-task notifications newest first.
    /// </summary>
    /// <param name="context">The NeuBell request context.</param>
    /// <param name="cancellationToken">Token checked before snapshot creation.</param>
    /// <returns>The provider snapshot.</returns>
    public ValueTask<NeuBellSnapshot> GetSnapshotAsync(
        NeuBellRequestContext context,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var items = _items.Reverse().ToList();
        return ValueTask.FromResult(new NeuBellSnapshot(
            ProviderId,
            ModuleUid,
            "NeuCharPivot Loop Task",
            "fa fa-repeat",
            true,
            items));
    }
}

public sealed class NeuCharPivotLoopTaskHostedService : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(15);
    private readonly IBackgroundTenantScopeFactory _tenantScopeFactory;
    private readonly ILogger<NeuCharPivotLoopTaskHostedService> _logger;

    public NeuCharPivotLoopTaskHostedService(
        IBackgroundTenantScopeFactory tenantScopeFactory,
        ILogger<NeuCharPivotLoopTaskHostedService> logger)
    {
        _tenantScopeFactory = tenantScopeFactory;
        _logger = logger;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Polls due tasks every fifteen seconds and isolates each polling-cycle failure
    /// so a transient task error does not terminate the hosted service.
    /// </remarks>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PollInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await RunDueTasksAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "扫描 NeuCharPivot Loop Task 失败，将在下一个周期重试。");
            }
        }
    }

    /// <summary>
    /// Loads up to twenty due loop tasks, executes their protected Function parameters,
    /// persists execution logs/status, and optionally publishes NeuBell/workflow results.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the polling cycle.</param>
    private async Task RunDueTasksAsync(CancellationToken cancellationToken)
    {
        await _tenantScopeFactory.ForEachEnabledTenantAsync(
            RunDueTasksInTenantScopeAsync,
            cancellationToken).ConfigureAwait(false);
    }

    private async Task RunDueTasksInTenantScopeAsync(
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
    {
        var loopTaskService = serviceProvider.GetRequiredService<NeuCharPivotLoopTaskService>();
        var functionEntityService = serviceProvider.GetRequiredService<NeuCharPivotFunctionService>();
        var pivotConfigurationService = serviceProvider.GetRequiredService<NeuCharPivotConfigurationService>();
        var functionService = serviceProvider.GetRequiredService<NeuCharFunctionService>();
        var logService = serviceProvider.GetRequiredService<NeuCharExecutionLogService>();
        var parameterProtector = serviceProvider.GetRequiredService<NeuCharParameterProtector>();
        var neuBellProvider = serviceProvider.GetRequiredService<NeuCharPivotNeuBellProvider>();
        var neuBellPublisher = serviceProvider.GetService<INeuBellPublisher>();
        var workflowProvider = serviceProvider.GetService<IWorkflowFunctionCallingProvider>();
        var now = DateTime.UtcNow;
        var dueTasks = await loopTaskService.GetFullListAsync(
            z => z.Enabled && z.NextRunAt != null && z.NextRunAt <= now,
            z => z.NextRunAt,
            OrderingType.Ascending).ConfigureAwait(false);

        foreach (var task in dueTasks.Take(20))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var function = await functionEntityService.GetObjectAsync(z => z.Id == task.FunctionId)
                .ConfigureAwait(false);
            if (function == null)
            {
                const string error = "关联的 NeuCharPivot Function 已不存在，Loop Task 已自动停用。";
                task.MarkStarted();
                task.DisableForError(error);
                await loopTaskService.SaveObjectAsync(task).ConfigureAwait(false);
                var missingLog = new NeuCharExecutionLog(
                    "loop-task",
                    task.Id,
                    null,
                    null,
                    $"Function #{task.FunctionId}",
                    $"loop-{task.Id}-{Guid.NewGuid():N}");
                missingLog.Complete(false, null, error);
                await logService.SaveObjectAsync(missingLog).ConfigureAwait(false);
                if (task.UseNeuBell)
                {
                    neuBellProvider.AddResult(task.Id, $"Function #{task.FunctionId}", false, DateTimeOffset.UtcNow);
                    if (neuBellPublisher != null)
                    {
                        await neuBellPublisher.NotifyChangedAsync(
                            NeuCharPivotNeuBellProvider.ProviderName,
                            cancellationToken).ConfigureAwait(false);
                    }
                }
                continue;
            }

            var pivotConfiguration = await pivotConfigurationService.GetObjectAsync(
                    z => z.Id == function.PivotId && z.AdminUserId == task.AdminUserId)
                .ConfigureAwait(false);
            if (pivotConfiguration == null)
            {
                const string error = "关联的 NeuCharPivot 配置不属于当前 Loop Task 所有者，Loop Task 已自动停用。";
                task.MarkStarted();
                task.DisableForError(error);
                await loopTaskService.SaveObjectAsync(task).ConfigureAwait(false);
                var ownerLog = new NeuCharExecutionLog(
                    "loop-task",
                    task.Id,
                    function.ModuleUid,
                    function.FunctionKey,
                    function.FunctionName,
                    $"loop-{task.Id}-{Guid.NewGuid():N}");
                ownerLog.Complete(false, null, error);
                await logService.SaveObjectAsync(ownerLog).ConfigureAwait(false);
                continue;
            }


            task.MarkStarted();
            await loopTaskService.SaveObjectAsync(task).ConfigureAwait(false);

            var correlationId = $"loop-{task.Id}-{Guid.NewGuid():N}";
            var log = new NeuCharExecutionLog(
                "loop-task",
                task.Id,
                function.ModuleUid,
                function.FunctionKey,
                function.FunctionName,
                correlationId);
            await logService.SaveObjectAsync(log).ConfigureAwait(false);

            try
            {
                var executionParameters = parameterProtector.Unprotect(task.ParametersJson);
                var result = await functionService.ExecuteAsync(
                    function.ModuleUid,
                    function.FunctionKey,
                    executionParameters,
                    cancellationToken).ConfigureAwait(false);
                var resultText = result.Data?.ToString();
                task.MarkCompleted(result.Success, result.ErrorMessage);
                log.Complete(result.Success, resultText, result.ErrorMessage);
                await loopTaskService.SaveObjectAsync(task).ConfigureAwait(false);
                await logService.SaveObjectAsync(log).ConfigureAwait(false);
                await TriggerWorkflowAsync(
                    task,
                    function,
                    result.Success,
                    resultText,
                    result.ErrorMessage,
                    logService,
                    workflowProvider,
                    cancellationToken).ConfigureAwait(false);

                if (task.UseNeuBell)
                {
                    neuBellProvider.AddResult(task.Id, function.FunctionName, result.Success, DateTimeOffset.UtcNow);
                    if (neuBellPublisher != null)
                    {
                        await neuBellPublisher.NotifyChangedAsync(
                            NeuCharPivotNeuBellProvider.ProviderName,
                            cancellationToken).ConfigureAwait(false);
                    }
                }
            }
            catch (Exception ex)
            {
                task.MarkCompleted(false, ex.Message);
                log.Complete(false, null, ex.ToString());
                await loopTaskService.SaveObjectAsync(task).ConfigureAwait(false);
                await logService.SaveObjectAsync(log).ConfigureAwait(false);
                await TriggerWorkflowAsync(
                    task,
                    function,
                    false,
                    null,
                    ex.Message,
                    logService,
                    workflowProvider,
                    cancellationToken).ConfigureAwait(false);
                if (task.UseNeuBell)
                {
                    neuBellProvider.AddResult(task.Id, function.FunctionName, false, DateTimeOffset.UtcNow);
                    if (neuBellPublisher != null)
                    {
                        await neuBellPublisher.NotifyChangedAsync(
                            NeuCharPivotNeuBellProvider.ProviderName,
                            cancellationToken).ConfigureAwait(false);
                    }
                }
                _logger.LogError(ex, "Loop Task 执行异常：TaskId={TaskId}", task.Id);
            }
        }
    }

    /// <summary>
    /// Sends a completed loop-task result to its configured workflow and persists
    /// a separate workflow execution log.
    /// </summary>
    /// <param name="task">The completed loop task.</param>
    /// <param name="function">The executed pivot function.</param>
    /// <param name="succeeded">Whether the Function succeeded.</param>
    /// <param name="result">The Function result text.</param>
    /// <param name="error">The Function error text.</param>
    /// <param name="logService">The execution log service.</param>
    /// <param name="workflowProvider">The optional workflow provider.</param>
    /// <param name="cancellationToken">Token used to cancel workflow execution.</param>
    private static async Task TriggerWorkflowAsync(
        NeuCharPivotLoopTask task,
        NeuCharPivotFunction function,
        bool succeeded,
        string result,
        string error,
        NeuCharExecutionLogService logService,
        IWorkflowFunctionCallingProvider workflowProvider,
        CancellationToken cancellationToken)
    {
        if (!task.WorkflowId.HasValue)
        {
            return;
        }

        var workflowLog = new NeuCharExecutionLog(
            "loop-workflow",
            task.Id,
            function.ModuleUid,
            task.WorkflowId.Value.ToString(),
            $"Workflow #{task.WorkflowId.Value}",
            $"loop-workflow-{task.Id}-{Guid.NewGuid():N}");
        await logService.SaveObjectAsync(workflowLog).ConfigureAwait(false);

        WorkflowFunctionCallingResult workflowResult;
        try
        {
            if (workflowProvider == null)
            {
                workflowResult = new WorkflowFunctionCallingResult(
                    false,
                    null,
                    "NeuChar Workflow 模块未安装或未开启。");
            }
            else
            {
                var input = JsonSerializer.Serialize(new
                {
                    taskId = task.Id,
                    functionId = function.Id,
                    functionKey = function.FunctionKey,
                    functionName = function.FunctionName,
                    succeeded,
                    data = result,
                    error,
                    completedAt = DateTimeOffset.UtcNow
                });
                workflowResult = await workflowProvider.ExecuteAsync(
                    task.WorkflowId.Value,
                    task.AdminUserId,
                    input,
                    null,
                    cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            workflowResult = new WorkflowFunctionCallingResult(false, null, ex.Message);
        }

        workflowLog.Complete(
            workflowResult.Success,
            workflowResult.Output,
            workflowResult.ErrorMessage);
        await logService.SaveObjectAsync(workflowLog).ConfigureAwait(false);
    }
}
