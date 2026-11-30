/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: Start.cshtml.cs
    File description: Start.cshtml.cs related implementation

    Created by: Senparc - 20241028

    Modified by: Senparc - 20260729
    Change description: v0.2.0 enhance admin interaction and secure desktop Admin Chat synchronization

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

using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Senparc.Areas.Admin.OHS.Local.PL;
using Senparc.CO2NET.Cache;
using Senparc.CO2NET.Extensions;
using Senparc.CO2NET.Helpers;
using Senparc.CO2NET.Trace;
using Senparc.Ncf.AreaBase.Admin.Filters;
using Senparc.Ncf.Core.AppServices;
using Senparc.Ncf.Core.Enums;
using Senparc.Ncf.Shared.Abstractions.Events;
using Senparc.Ncf.Service;
using Senparc.Ncf.XncfBase;
using Senparc.Ncf.XncfBase.FunctionRenders;
using Senparc.Ncf.XncfBase.Functions;
using Senparc.Ncf.XncfBase.Threads;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Localization;
using Senparc.Areas.Admin;
using Senparc.Areas.Admin.Domain;
using Senparc.Areas.Admin.Domain.Services;
using Senparc.Areas.Admin.Domain.Models.DatabaseModel;
using Senparc.Ncf.Core.WorkContext.Provider;
using Senparc.Ncf.Core.Models;
using Microsoft.EntityFrameworkCore;
using Senparc.Ncf.Shared.Abstractions.ChatAgent;
using Senparc.Xncf.NeuCharWorkflow.Abstractions.Workflow;

namespace Senparc.Areas.Admin.Areas.Admin.Pages
{
    [IgnoreAuth]
    [AdminAuthorize(BackendJwtAuthorizeAttribute.SuperAdminPolicyName)]
    public class XncfModuleStartModel(IServiceProvider serviceProvider, XncfModuleService xncfModuleService,
        Senparc.Ncf.Service.SysMenuService sysMenuService,
        NeuCharFunctionService neuCharFunctionService,
        NeuCharPivotService neuCharPivotService,
        NeuCharPivotFunctionService neuCharPivotFunctionService,
        NeuCharPivotLoopTaskService neuCharPivotLoopTaskService,
        NeuCharExecutionLogService neuCharExecutionLogService,
        NeuCharParameterProtector neuCharParameterProtector,
        IEventBusRequestClient eventBusRequestClient,
        IAdminWorkContextProvider adminWorkContextProvider,
        AdminUserInfoService adminUserInfoService,
        IEnumerable<IWorkflowFunctionCallingProvider> workflowProviders) : BaseAdminPageModel(serviceProvider)
    {
        private readonly Senparc.Ncf.Service.SysMenuService _sysMenuService = sysMenuService;
        public Senparc.Ncf.Core.Models.DataBaseModel.XncfModule XncfModule { get; set; }
        //public Dictionary<IXncfFunction, List<FunctionParameterInfo>> FunctionParameterInfoCollection { get; set; } = new Dictionary<IXncfFunction, List<FunctionParameterInfo>>();

        XncfModuleService _xncfModuleService = xncfModuleService;
        IServiceProvider _serviceProvider = serviceProvider;
        private readonly IStringLocalizer<AdminResource> _localizer = serviceProvider.GetRequiredService<IStringLocalizer<AdminResource>>();
        private readonly NeuCharFunctionService _neuCharFunctionService = neuCharFunctionService;
        private readonly NeuCharPivotService _neuCharPivotService = neuCharPivotService;
        private readonly NeuCharPivotFunctionService _neuCharPivotFunctionService = neuCharPivotFunctionService;
        private readonly NeuCharPivotLoopTaskService _neuCharPivotLoopTaskService = neuCharPivotLoopTaskService;
        private readonly NeuCharExecutionLogService _neuCharExecutionLogService = neuCharExecutionLogService;
        private readonly NeuCharParameterProtector _neuCharParameterProtector = neuCharParameterProtector;
        private readonly IEventBusRequestClient _eventBusRequestClient = eventBusRequestClient;
        private readonly IAdminWorkContextProvider _adminWorkContextProvider = adminWorkContextProvider;
        private readonly AdminUserInfoService _adminUserInfoService = adminUserInfoService;
        private readonly IWorkflowFunctionCallingProvider _workflowProvider = workflowProviders?.FirstOrDefault();

        public List<string> XncfModuleUpdateLog { get; set; }

        /// <summary>
        /// Gets the registered worker-thread information exposed by the page model.
        /// </summary>
        public IEnumerable<KeyValuePair<ThreadInfo, Thread>> RegisteredThreadInfo { get; set; }

        /// <summary>
        /// Gets whether the module detail view encountered a function metadata
        /// loading failure and should request a module update.
        /// </summary>
        public bool MustUpdate { get; set; }

        public string Msg { get; set; }
        public object Obj { get; set; }

        /// <summary>
        /// Handles the module start-page request. The current implementation
        /// intentionally performs no data loading because the page obtains its
        /// module data through the dedicated AJAX handlers.
        /// </summary>
        public async Task OnGetAsync()
        {
            await Task.CompletedTask;
            //            if (uid.IsNullOrEmpty())
            //            {
            //Legacy comment translated to English.
            //            }


            //            XncfModule = await _xncfModuleService.GetObjectAsync(z => z.Uid == uid).ConfigureAwait(false);

            //            if (XncfModule == null)
            //            {
            //Legacy comment translated to English.
            //            }

            //            if (!XncfModule.UpdateLog.IsNullOrEmpty())
            //            {
            //                XncfModuleUpdateLog = XncfModule.UpdateLog
            //                    .Split(new[] { "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries)
            //                    .ToList();
            //            }
            //            else
            //            {
            //                XncfModuleUpdateLog = new List<string>();
            //            }

            //            XncfRegister = Senparc.Ncf.XncfBase.Register.RegisterList.FirstOrDefault(z => z.Uid == uid);
            //            if (XncfRegister == null)
            //            {
            //Legacy comment translated to English.
            //            }

            //            try
            //            {
            //                foreach (var functionType in XncfRegister.Functions)
            //                {
            //Legacy comment translated to English.
            //                    FunctionParameterInfoCollection[function] = await function.GetFunctionParameterInfoAsync(_serviceProvider, true);
            //                }
            //            }
            //            catch (Exception ex)
            //            {
            //Legacy comment translated to English.
            //Legacy comment translated to English.
            //                MustUpdate = true;
            //            }

            //            RegisteredThreadInfo = XncfRegister.RegisteredThreadInfo;
        }

        /// <summary>
        /// Returns the registered module capabilities, including exposed functions,
        /// registered threads, and database metadata.
        /// </summary>
        /// <param name="uid">The registered module UID.</param>
        /// <returns>An <see cref="OkObjectResult"/> containing the capability snapshot.</returns>
        public async Task<IActionResult> OnGetCapabilitiesAsync(string uid)
        {
            var register = XncfRegisterManager.RegisterList.FirstOrDefault(z => z.Uid == uid);
            if (register == null) return NotFound(_localizer["Xncf.ModuleNotLoaded"]);
            var functions = new List<object>();
            if (Senparc.Ncf.XncfBase.Register.FunctionRenderCollection.TryGetValue(register.GetType(), out var group))
            {
                functions.AddRange(group.Values.Select(z => new { key = z.Key, name = z.FunctionRenderAttribute.Name, description = z.FunctionRenderAttribute.Description }));
            }
            var database = register as IXncfDatabase;
            return Ok(new
            {
                interfaces = register.GetType().GetInterfaces().Select(z => z.Name).OrderBy(z => z),
                functions,
                threadCount = register.RegisteredThreadInfo?.Count() ?? 0,
                hasDatabase = database != null,
                databasePrefix = database?.DatabaseUniquePrefix,
                dbContextType = database?.TryGetXncfDatabaseDbContextType?.FullName
            });
        }

        /// <summary>
        /// Verifies the administrator password and returns entity/table and migration metadata
        /// for a registered module database.
        /// </summary>
        /// <param name="request">The module UID and administrator password used for verification.</param>
        /// <returns>An action result containing entity metadata or a localized authorization failure.</returns>
        public async Task<IActionResult> OnPostEntitiesAsync([FromBody] EntityInsightRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Uid) || string.IsNullOrEmpty(request.Password))
                return BadRequest(_localizer["Xncf.PasswordRequired"]);
            var register = XncfRegisterManager.RegisterList.FirstOrDefault(z => z.Uid == request.Uid);
            if (register == null) return NotFound(_localizer["Xncf.ModuleNotLoaded"]);
            var admin = await _adminUserInfoService.GetObjectAsync(z => z.Id == _adminWorkContextProvider.GetAdminWorkContext().AdminUserId).ConfigureAwait(false);
            if (admin == null || !admin.CheckPassword(request.Password)) return StatusCode(401, _localizer["Xncf.PasswordVerificationFailed"]);
            var database = register as IXncfDatabase;
            if (database == null) return Ok(new { entityCount = 0, entities = Array.Empty<object>(), databasePrefix = (string)null, appliedMigrations = Array.Empty<string>(), pendingMigrations = Array.Empty<string>() });
            var db = _serviceProvider.GetService(database.TryGetXncfDatabaseDbContextType) as DbContext;
            var entities = new List<object>();
            foreach (var type in register.GetType().Assembly.GetTypes().Where(z => !z.IsAbstract && !z.IsInterface && IsEntityType(z)))
            {
                var tableName = type.GetCustomAttributes(typeof(System.ComponentModel.DataAnnotations.Schema.TableAttribute), false).OfType<System.ComponentModel.DataAnnotations.Schema.TableAttribute>().FirstOrDefault()?.Name ?? database.DatabaseUniquePrefix + type.Name + "s";
                long? rowCount = null;
                if (db != null)
                {
                    try
                    {
                        var set = (IQueryable)typeof(DbContext).GetMethods()
                            .First(z => z.Name == nameof(DbContext.Set) && z.IsGenericMethod && z.GetParameters().Length == 0)
                            .MakeGenericMethod(type).Invoke(db, null);
                        rowCount = await set.Cast<object>().LongCountAsync(HttpContext.RequestAborted).ConfigureAwait(false);
                    }
                    catch (InvalidOperationException) { }
                }
                entities.Add(new { tableName, entityName = type.FullName, rowCount, columns = type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(z => z.Name != "ConcurrencyStamp").Select(z => new { name = z.Name, type = z.PropertyType.Name }) });
            }
            var applied = db == null ? Array.Empty<string>() : (await db.Database.GetAppliedMigrationsAsync(HttpContext.RequestAborted).ConfigureAwait(false)).ToArray();
            var pending = db == null ? Array.Empty<string>() : (await db.Database.GetPendingMigrationsAsync(HttpContext.RequestAborted).ConfigureAwait(false)).ToArray();
            return Ok(new { entityCount = entities.Count, entities, databasePrefix = database.DatabaseUniquePrefix, appliedMigrations = applied, pendingMigrations = pending });
        }

        /// <summary>
        /// Determines whether a reflected type derives from the NCF entity base
        /// used by module database models.
        /// </summary>
        /// <param name="type">The reflected CLR type to inspect.</param>
        /// <returns><see langword="true"/> when an entity-base ancestor is found.</returns>
        private static bool IsEntityType(Type type)
        {
            var current = type.BaseType;
            while (current != null && current != typeof(object))
            {
                if ((current.FullName ?? "").StartsWith("Senparc.Ncf.Core.Models.EntityBase", StringComparison.Ordinal)) return true;
                current = current.BaseType;
            }
            return false;
        }

        public sealed class EntityInsightRequest
        {
            public string Uid { get; set; }
            public string Password { get; set; }
        }

        /// <summary>
        /// Changes the persisted module state and redirects to the module start page.
        /// </summary>
        /// <param name="id">The persisted module identifier.</param>
        /// <param name="toState">The target module state.</param>
        /// <returns>A redirect to the changed module's start page.</returns>
        /// <exception cref="Exception">Thrown when the module identifier does not exist.</exception>
        public async Task<IActionResult> OnGetChangeStateAsync(int id, XncfModules_State toState)
        {
            var module = await _xncfModuleService.GetObjectAsync(z => z.Id == id).ConfigureAwait(false);

            if (module == null)
            {
                throw new Exception(_localizer["Xncf.ModuleNotAdded"]);
            }

            module.UpdateState(toState);
            await _xncfModuleService.SaveObjectAsync(module).ConfigureAwait(false);
            base.SetMessager(MessageType.success, _localizer["Xncf.StateChangedSuccess"]);
            return RedirectToPage("Start", new { uid = module.Uid });
        }

        /// <summary>
        /// Executes a registered module function with the supplied serialized parameters
        /// and returns HTML-safe result data for the administration page.
        /// </summary>
        /// <param name="executeFuncParamDto2">The module UID, function name, and serialized parameters.</param>
        /// <returns>A JSON result containing success, output, error, and temporary request identifiers.</returns>
        public async Task<IActionResult> OnPostRunFunctionAsync([FromBody] ExecuteFuncParamDto2 executeFuncParamDto2)
        {
            var result = await _neuCharFunctionService.ExecuteAsync(
                executeFuncParamDto2.XncfUid,
                executeFuncParamDto2.XncfFunctionName,
                executeFuncParamDto2.XncfFunctionParams,
                HttpContext.RequestAborted).ConfigureAwait(false);
            var returnData = result.Data is string stringData
                ? stringData.HtmlEncode()
                : result.Data?.ToJson().HtmlEncode();

            var data = new
            {
                success = result.Success,
                msg = returnData,
                log = returnData,
                exception = result.ErrorMessage,
                tempId = result.RequestTempId
            };
            return new JsonResult(data);
        }

        /// <summary>
        /// Loads the NeuCharPivot snapshot for a module and returns workflow options,
        /// loop-task execution state, and the UI projection used by the module page.
        /// </summary>
        /// <param name="uid">The module UID whose pivot snapshot is requested.</param>
        /// <returns>The pivot response, or JSON null when no snapshot exists.</returns>
        public async Task<IActionResult> OnGetNeuCharPivotAsync(string uid)
        {
            var snapshot = await _neuCharPivotService.GetSnapshotAsync(uid, HttpContext.RequestAborted)
                .ConfigureAwait(false);
            if (snapshot == null)
            {
                return Ok(null);
            }

            var workflowOptions = await GetWorkflowOptionsAsync(HttpContext.RequestAborted)
                .ConfigureAwait(false);
            var runningTaskIds = await GetRunningLoopTaskIdsAsync(snapshot)
                .ConfigureAwait(false);
            return Ok(ToPivotResponse(snapshot, workflowOptions, runningTaskIds));
        }

        /// <summary>
        /// Sends a natural-language pivot generation/refinement request through the
        /// event-bus ChatAgent and returns the refreshed module snapshot.
        /// </summary>
        /// <param name="request">The module UID, optional requirement, and AI model identifier.</param>
        /// <returns>The refreshed pivot response or an HTTP validation/provider error.</returns>
        public async Task<IActionResult> OnPostGenerateNeuCharPivotAsync(
            [FromBody] GenerateNeuCharPivotRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.XncfUid))
            {
                return BadRequest("模块 UID 不能为空。");
            }
            if (request.UserRequirement?.Length > 10_000)
            {
                return BadRequest("生成要求不能超过 10000 个字符。");
            }

            var current = await _neuCharPivotService.GetSnapshotAsync(
                request.XncfUid,
                HttpContext.RequestAborted).ConfigureAwait(false);
            var operation = current == null
                ? ChatAgentOperation.GenerateNeuCharPivot
                : ChatAgentOperation.RefineNeuCharPivot;
            var adminUserId = _adminWorkContextProvider.GetAdminWorkContext().AdminUserId;
            var eventRequest = new ChatAgentRequestEvent(
                operation,
                Register.ModuleUid,
                request.XncfUid,
                adminUserId,
                request.AiModelId,
                request.UserRequirement,
                current?.Configuration.LayoutSchemaJson,
                current?.Configuration.ChatSessionId);
            ChatAgentResponseEvent response;
            try
            {
                response = await _eventBusRequestClient.RequestAsync<ChatAgentResponseEvent>(
                    eventRequest,
                    TimeSpan.FromMinutes(3),
                    HttpContext.RequestAborted).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                return StatusCode(504, "ChatAgent 生成超时，请稍后重试；本次异常会保留在服务端日志中。");
            }
            if (!response.Success)
            {
                return BadRequest(response.ErrorMessage ?? response.Message);
            }

            var snapshot = await _neuCharPivotService.GetSnapshotAsync(
                request.XncfUid,
                HttpContext.RequestAborted).ConfigureAwait(false);
            var workflowOptions = await GetWorkflowOptionsAsync(HttpContext.RequestAborted)
                .ConfigureAwait(false);
            var runningTaskIds = await GetRunningLoopTaskIdsAsync(snapshot)
                .ConfigureAwait(false);
            return Ok(ToPivotResponse(snapshot, workflowOptions, runningTaskIds));
        }

        /// <summary>
        /// Validates, protects, and persists the schedule and parameters for one
        /// visible NeuCharPivot function loop task.
        /// </summary>
        /// <param name="request">The function, schedule, protected-parameter, and workflow settings.</param>
        /// <returns>The saved loop-task summary or an HTTP 400 validation response.</returns>
        public async Task<IActionResult> OnPostSaveLoopTaskAsync([FromBody] SaveLoopTaskRequest request)
        {
            if (request == null || request.FunctionId <= 0 || request.ParametersJson?.Length > 1_000_000)
            {
                return BadRequest("Loop Task 请求无效，参数不能超过 1000000 个字符。");
            }
            var function = await _neuCharPivotFunctionService.GetObjectAsync(z => z.Id == request.FunctionId)
                .ConfigureAwait(false);
            if (function == null || !function.Visible)
            {
                return BadRequest("NeuCharPivot Function 不存在。");
            }

            var catalog = await _neuCharFunctionService.GetCatalogAsync(
                function.ModuleUid,
                true,
                HttpContext.RequestAborted).ConfigureAwait(false);
            var descriptor = catalog.FirstOrDefault(z => string.Equals(
                z.FunctionKey,
                function.FunctionKey,
                StringComparison.OrdinalIgnoreCase));
            if (descriptor == null)
            {
                return BadRequest("Function 在当前模块版本中已不存在。");
            }
            if (request.Enabled && !descriptor.ModuleAvailable)
            {
                return BadRequest("模块未安装、未加载或未开启，不能启用 Loop Task。");
            }
            var task = await _neuCharPivotLoopTaskService.GetObjectAsync(z => z.FunctionId == function.Id)
                .ConfigureAwait(false);
            var secretNames = descriptor.Parameters
                .Where(z => z.ParameterType == ParameterType.Password)
                .Select(z => z.Name)
                .ToArray();
            string plainParameters;
            string protectedParameters;
            try
            {
                plainParameters = _neuCharParameterProtector.MergeWithExisting(
                    request.ParametersJson,
                    task?.ParametersJson,
                    secretNames);
                protectedParameters = _neuCharParameterProtector.Protect(plainParameters, secretNames);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ex.Message);
            }
            var validationError = NeuCharFunctionService.ValidateRequiredParameters(
                descriptor.Parameters,
                plainParameters);
            if (request.Enabled && validationError != null)
            {
                return BadRequest(validationError);
            }

            var workflowId = request.WorkflowId > 0 ? request.WorkflowId : null;
            if (workflowId.HasValue)
            {
                var workflows = await GetWorkflowOptionsAsync(HttpContext.RequestAborted)
                    .ConfigureAwait(false);
                if (!workflows.Any(workflow => workflow.Id == workflowId.Value))
                {
                    return BadRequest("关联的 Workflow 不存在、未启用，或当前管理员无权访问。");
                }
            }

            task ??= new NeuCharPivotLoopTask(
                function.Id,
                _adminWorkContextProvider.GetAdminWorkContext().AdminUserId);
            task.Configure(
                request.IntervalSeconds,
                protectedParameters,
                request.Enabled,
                request.UseNeuBell,
                workflowId);
            await _neuCharPivotLoopTaskService.SaveObjectAsync(task).ConfigureAwait(false);
            return Ok(new
            {
                task.Id,
                task.FunctionId,
                task.IntervalSeconds,
                task.Enabled,
                task.UseNeuBell,
                task.WorkflowId,
                task.NextRunAt,
                task.LastRunAt,
                task.LastSucceeded,
                task.LastError
            });
        }

        /// <summary>
        /// Executes one visible NeuCharPivot function and records its result as a
        /// pivot execution log entry.
        /// </summary>
        /// <param name="request">The function identifier and serialized parameters.</param>
        /// <returns>The function result or an HTTP 400 validation response.</returns>
        public async Task<IActionResult> OnPostRunPivotFunctionAsync([FromBody] RunPivotFunctionRequest request)
        {
            if (request == null || request.FunctionId <= 0)
            {
                return BadRequest("NeuCharPivot Function 请求无效。");
            }
            var function = await _neuCharPivotFunctionService.GetObjectAsync(z => z.Id == request.FunctionId)
                .ConfigureAwait(false);
            if (function == null || !function.Visible)
            {
                return BadRequest("NeuCharPivot Function 不存在或已失效。");
            }

            var log = new NeuCharExecutionLog(
                "pivot",
                function.Id,
                function.ModuleUid,
                function.FunctionKey,
                function.FunctionName,
                $"pivot-{Guid.NewGuid():N}");
            await _neuCharExecutionLogService.SaveObjectAsync(log).ConfigureAwait(false);
            var result = await _neuCharFunctionService.ExecuteAsync(
                function.ModuleUid,
                function.FunctionKey,
                request.ParametersJson,
                HttpContext.RequestAborted).ConfigureAwait(false);
            log.Complete(result.Success, result.Data?.ToString(), result.ErrorMessage);
            await _neuCharExecutionLogService.SaveObjectAsync(log).ConfigureAwait(false);
            return Ok(result);
        }

        /// <summary>
        /// Projects a module pivot snapshot into the JSON model consumed by the
        /// module start page, including function availability and summary counts.
        /// </summary>
        /// <param name="snapshot">The current module pivot snapshot.</param>
        /// <param name="workflowOptions">The workflows available to the administrator.</param>
        /// <param name="runningTaskIds">The loop-task function IDs currently executing.</param>
        /// <returns>The page-facing pivot response object.</returns>
        private object ToPivotResponse(
            NeuCharPivotSnapshot snapshot,
            IReadOnlyList<NeuCharPivotWorkflowOption> workflowOptions,
            IReadOnlySet<int> runningTaskIds)
        {
            var visibleFunctions = snapshot.Functions.Where(function => function.Visible).ToList();
            var loopTasks = visibleFunctions
                .Select(function => snapshot.LoopTasks.TryGetValue(function.Id, out var task) ? task : null)
                .Where(task => task != null)
                .ToList();

            return new
            {
                configuration = new
                {
                    snapshot.Configuration.Id,
                    snapshot.Configuration.ModuleUid,
                    snapshot.Configuration.Name,
                    snapshot.Configuration.UserRequirement,
                    snapshot.Configuration.LayoutSchemaJson,
                    snapshot.Configuration.AiModelId,
                    snapshot.Configuration.ChatSessionId,
                    snapshot.Configuration.Revision,
                    snapshot.Configuration.LastGeneratedAt,
                    snapshot.Configuration.LastError
                },
                functions = snapshot.Functions.Select(function => new
                {
                    function.Id,
                    function.ModuleUid,
                    function.FunctionKey,
                    function.FunctionName,
                    function.Description,
                    parameterSchemaJson = _neuCharPivotService.GetCurrentParameterSchemaJson(
                        function,
                        snapshot.FunctionCatalog),
                    function.UiSchemaJson,
                    function.DefaultParametersJson,
                    function.ModuleVersion,
                    function.Sort,
                    function.Visible,
                    available = snapshot.FunctionAvailability.TryGetValue(function.Id, out var available) && available,
                    loopTask = snapshot.LoopTasks.TryGetValue(function.Id, out var task) ? new
                    {
                        task.Id,
                        task.IntervalSeconds,
                        task.Enabled,
                        task.UseNeuBell,
                        task.WorkflowId,
                        isRunning = runningTaskIds.Contains(task.Id),
                        task.NextRunAt,
                        task.LastRunAt,
                        task.LastSucceeded,
                        task.LastError
                    } : null
                }),
                snapshot.ModuleAvailable,
                snapshot.ModuleState,
                workflowOptions,
                summary = new
                {
                    moduleCount = 1,
                    availableModuleCount = snapshot.ModuleAvailable ? 1 : 0,
                    functionCount = visibleFunctions.Count,
                    availableFunctionCount = visibleFunctions.Count(function =>
                        snapshot.FunctionAvailability.TryGetValue(function.Id, out var available) && available),
                    loopTaskCount = loopTasks.Count,
                    enabledLoopTaskCount = loopTasks.Count(task => task.Enabled),
                    runningLoopTaskCount = loopTasks.Count(task => runningTaskIds.Contains(task.Id)),
                    waitingLoopTaskCount = loopTasks.Count(task =>
                        task.Enabled && !runningTaskIds.Contains(task.Id) && task.NextRunAt.HasValue),
                    failedLoopTaskCount = loopTasks.Count(task => task.LastSucceeded == false),
                    workflowLoopTaskCount = loopTasks.Count(task => task.WorkflowId.HasValue),
                    workflowCount = workflowOptions.Count
                }
            };
        }

        /// <summary>
        /// Loads workflow descriptors visible to the current administrator and maps
        /// them to loop-task configuration options.
        /// </summary>
        /// <param name="cancellationToken">Token used while querying the workflow provider.</param>
        /// <returns>Available workflow options, or an empty list when unavailable.</returns>
        private async Task<IReadOnlyList<NeuCharPivotWorkflowOption>> GetWorkflowOptionsAsync(
            CancellationToken cancellationToken)
        {
            if (_workflowProvider == null)
            {
                return Array.Empty<NeuCharPivotWorkflowOption>();
            }

            var adminUserId = _adminWorkContextProvider.GetAdminWorkContext().AdminUserId;
            var workflows = await _workflowProvider.GetAvailableAsync(adminUserId, cancellationToken)
                .ConfigureAwait(false);
            return workflows
                .Select(workflow => new NeuCharPivotWorkflowOption(
                    workflow.Id,
                    workflow.Name,
                    workflow.Description ?? string.Empty,
                    workflow.Parameters?.Select(parameter => parameter.Name).ToList()
                        ?? new List<string>()))
                .ToList();
        }

        /// <summary>
        /// Finds unfinished loop-task execution logs for functions in the supplied snapshot.
        /// </summary>
        /// <param name="snapshot">The snapshot whose function IDs are inspected.</param>
        /// <returns>The set of function IDs with active loop-task executions.</returns>
        private async Task<IReadOnlySet<int>> GetRunningLoopTaskIdsAsync(
            NeuCharPivotSnapshot snapshot)
        {
            var functionIds = snapshot.Functions.Select(function => function.Id).ToHashSet();
            if (functionIds.Count == 0)
            {
                return new HashSet<int>();
            }

            var logs = await _neuCharExecutionLogService.GetFullListAsync(
                log => log.SourceType == "loop-task" &&
                       log.FinishedAt == null &&
                       functionIds.Contains(log.SourceId)).ConfigureAwait(false);
            return logs.Select(log => log.SourceId).ToHashSet();
        }

        /// <summary>
        /// Downloads a cached module execution log and removes it from the cache afterward.
        /// </summary>
        /// <param name="tempId">The temporary cache identifier of the log.</param>
        /// <returns>A plain-text file response or a not-found message.</returns>
        public async Task<IActionResult> OnGetLogAsync(string tempId)
        {
            var cache = _serviceProvider.GetObjectCacheStrategyInstance();
            var log = await cache.GetAsync<string>(tempId);
            if (log == null)
            {
                return Content(_localizer["Xncf.LogFileNotFoundOrDownloaded"]);
            }

            await cache.RemoveFromCacheAsync(tempId);

            return File(Encoding.UTF8.GetBytes(log), "text/plain", $"xncf-log-{tempId}.txt");
        }

        /// <summary>
        /// Uninstalls the selected module, removes its menu and permissions, and returns success.
        /// </summary>
        /// <param name="id">The persisted module identifier.</param>
        /// <returns>An <see cref="OkObjectResult"/> containing <see langword="true"/> after uninstallation.</returns>
        /// <exception cref="Exception">Thrown when the module identifier does not exist.</exception>
        public async Task<IActionResult> OnPostDeleteAsync(int id)
        {
            var module = await _xncfModuleService.GetObjectAsync(z => z.Id == id).ConfigureAwait(false);

            if (module == null)
            {
                throw new Exception(_localizer["Xncf.ModuleNotAdded"]);
            }

            //delete the menu
            Func<Task> uninstall = async () =>
            {
                //delete the menu
                Senparc.Ncf.Service.SysRolePermissionService sysPermissionService =
                    _serviceProvider.GetService<Senparc.Ncf.Service.SysRolePermissionService>();
                var menu = await _sysMenuService.GetObjectAsync(z => z.Id == module.MenuId).ConfigureAwait(false);
                if (menu != null)
                {
                    //delete the menu
                    await _sysMenuService.DeleteObjectAsync(menu).ConfigureAwait(false);
                    //Legacy comment translated to English.
                    await sysPermissionService.DeleteAllAsync(_ => _.PermissionId == menu.Id);
                    //Legacy comment translated to English.
                    await _sysMenuService.GetMenuDtoByCacheAsync(true).ConfigureAwait(false);
                }
                await _xncfModuleService.DeleteObjectAsync(module).ConfigureAwait(false);
            };


            //Legacy comment translated to English.
            var register = XncfRegisterManager.RegisterList.FirstOrDefault(z => z.Uid == module.Uid);
            if (register == null)
            {
                //Legacy comment translated to English.
                await uninstall().ConfigureAwait(false);
            }
            else
            {
                await register.UninstallAsync(_serviceProvider, uninstall).ConfigureAwait(false);
            }

            return Ok(true);
        }


        /// <summary>
        /// Loads detailed persisted and registered metadata for one module.
        /// </summary>
        /// <param name="uid">The registered module UID.</param>
        /// <returns>An action result containing the module detail payload.</returns>
        public async Task<IActionResult> OnGetDetailAsync(string uid)
        {
            bool mustUpdate = false;
            if (uid.IsNullOrEmpty())
            {
                throw new Exception(_localizer["Xncf.ModuleIdNotProvided"]);
            }

            Ncf.Core.Models.DataBaseModel.XncfModule xncfModule = await _xncfModuleService.GetObjectAsync(z => z.Uid == uid).ConfigureAwait(false);

            if (xncfModule == null)
            {
                throw new Exception(_localizer["Xncf.ModuleNotAdded"]);
            }
            IEnumerable<string> xncfModuleUpdateLog = new List<string>();
            if (!xncfModule.UpdateLog.IsNullOrEmpty())
            {
                xncfModuleUpdateLog = xncfModule.UpdateLog
                    .Split(new[] { "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries)
                    .ToList();
            }

            IXncfRegister xncfRegister = XncfRegisterManager.RegisterList.FirstOrDefault(z => z.Uid == uid);
            if (xncfRegister == null)
            {
                // Keep stale database rows inspectable and removable after a module
                // has been removed from the current deployment.
                return Ok(new
                {
                    mustUpdate = true,
                    missingRegister = true,
                    missingRegisterMessage = _localizer[
                        "Xncf.ModuleMissingOrNotLoaded",
                        XncfRegisterManager.RegisterList.Count].Value,
                    xncfModule,
                    xncfModuleUpdateLog,
                    functionParameterInfoCollection = new Dictionary<
                        (string key, string name, string description),
                        List<FunctionParameterInfo>>(),
                    xncfRegister = new
                    {
                        AreaHomeUrl = (string)null,
                        MenuName = xncfModule.MenuName ?? xncfModule.Name ?? uid,
                        Icon = "fa fa-chain-broken",
                        Version = "",
                        Uid = uid,
                        areaPageMenuItems = Array.Empty<object>(),
                        Interfaces = Array.Empty<string>(),
                        FunctionCount = 0,
                        registeredThreadInfo = Array.Empty<object>()
                    }
                });
            }

            IDictionary<(string key, string name, string description), List<FunctionParameterInfo>> functionParameterInfoCollection = new Dictionary<(string key, string name, string description), List<FunctionParameterInfo>>();

            try
            {
                if (Senparc.Ncf.XncfBase.Register.FunctionRenderCollection.TryGetValue(xncfRegister.GetType(), out var functionGroup))
                {
                    //Legacy comment translated to English.
                    foreach (var functionBag in functionGroup.Values)
                    {
                        try
                        {
                            var result = await FunctionHelper.GetFunctionParameterInfoAsync(this._serviceProvider, functionBag, true);

                            var functionKey = functionBag.Key;
                            functionParameterInfoCollection[(functionKey, functionBag.FunctionRenderAttribute.Name, functionBag.FunctionRenderAttribute.Description)] = result;
                        }
                        catch (Exception ex)
                        {
                            SenparcTrace.BaseExceptionLog(ex);
                            throw new Exception(_localizer["Xncf.FunctionLoadError", functionBag.Key]);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                SenparcTrace.SendCustomLog("模块读取失败", @$"模块：{XncfModule?.Name} / {XncfModule?.MenuName} / {XncfModule?.Uid}
请尝试更新此模块后刷新页面！\r\n{ex.Message}\r\n{ex.StackTrace}");
                mustUpdate = true;
                //Legacy comment translated to English.
            }

            IEnumerable<KeyValuePair<ThreadInfo, Thread>> registeredThreadInfo = xncfRegister.RegisteredThreadInfo;
            return Ok(new
            {
                mustUpdate,
                xncfModule,
                xncfModuleUpdateLog,
                xncfRegister = new
                {
                    AreaHomeUrl = xncfRegister.GetAreaHomeUrl(),
                    xncfRegister.MenuName,
                    xncfRegister.Icon,
                    xncfRegister.Version,
                    xncfRegister.Uid,
                    areaPageMenuItems = (xncfRegister as Ncf.Core.Areas.IAreaRegister)?.AreaPageMenuItems ?? new List<Ncf.Core.Areas.AreaPageMenuItem>(),
                    Interfaces = xncfRegister.GetType().GetInterfaces().Select(z => z.Name),
                    FunctionCount = functionParameterInfoCollection.Count,
                    registeredThreadInfo = xncfRegister.RegisteredThreadInfo.Select(z => new
                    {
                        Key = new
                        {
                            z.Key.Name,
                            z.Key.StoryHtml
                        },
                        Value = new
                        {
                            z.Value.IsAlive,
                            IsBackground = z.Value.IsAlive ? new bool?(z.Value.IsBackground) : null,
                            ThreadState = z.Value.IsAlive ? new ThreadState?(z.Value.ThreadState) : null,
                            ThreadStateStr = z.Value.IsAlive ? z.Value.ThreadState.ToString() : null
                        }
                    })
                },
                functionParameterInfoCollection = functionParameterInfoCollection
                .Select(z => new
                {
                    Key = new
                    {
                        functionKey = z.Key.key,
                        z.Key.name,
                        z.Key.description
                    },
                    z.Value
                }).OrderBy(z => z.Key.name),
                registeredThreadInfo = registeredThreadInfo.Select(z => new
                {
                    Key = new
                    {
                        z.Key.Name,
                        z.Key.StoryHtml
                    },
                    Value = new
                    {
                        z.Value.IsAlive,
                        IsBackground = z.Value.IsAlive ? new bool?(z.Value.IsBackground) : null,
                        ThreadState = z.Value.IsAlive ? new ThreadState?(z.Value.ThreadState) : null,
                        ThreadStateStr = z.Value.IsAlive ? z.Value.ThreadState.ToString() : null
                    }
                })
            });
        }

        /// <summary>
        /// Changes the persisted module state for an AJAX caller.
        /// </summary>
        /// <param name="id">The persisted module identifier.</param>
        /// <param name="toState">The target module state.</param>
        /// <returns>An <see cref="OkObjectResult"/> containing <see langword="true"/> after persistence.</returns>
        public async Task<IActionResult> OnGetChangeStateAjaxAsync(int id, XncfModules_State toState)
        {
            var module = await _xncfModuleService.GetObjectAsync(z => z.Id == id).ConfigureAwait(false);

            if (module == null)
            {
                throw new Exception(_localizer["Xncf.ModuleNotAdded"]);
            }

            module.UpdateState(toState);
            await _xncfModuleService.SaveObjectAsync(module).ConfigureAwait(false);
            return Ok(true);
        }
    }

    public class ExecuteFuncParamDto2
    {
        [Required]
        public string XncfUid { get; set; }
        [Required]
        public string XncfFunctionName { get; set; }
        [Required]
        public string XncfFunctionParams { get; set; }
    }

    public sealed class GenerateNeuCharPivotRequest
    {
        [Required]
        public string XncfUid { get; set; }
        public string UserRequirement { get; set; }
        public int AiModelId { get; set; }
    }

    public sealed class SaveLoopTaskRequest
    {
        public int FunctionId { get; set; }
        public int IntervalSeconds { get; set; } = 300;
        public string ParametersJson { get; set; } = "{}";
        public bool Enabled { get; set; }
        public bool UseNeuBell { get; set; }
        public int? WorkflowId { get; set; }
    }

    public sealed class RunPivotFunctionRequest
    {
        public int FunctionId { get; set; }
        public string ParametersJson { get; set; } = "{}";
    }
}
