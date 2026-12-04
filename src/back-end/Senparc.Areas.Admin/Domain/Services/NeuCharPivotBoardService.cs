/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: NeuCharPivotBoardService.cs
    File description: Related implementation.


    Created by: Senparc - 20260901

    Modified by: Senparc - 20260915
    Change description: v0.8.0 Updated module behavior and related support.

    Modified by: Senparc - 20261101
    Change description: Updated module behavior and related support.

    Modified by: Senparc - 20261103
    Change description: v0.12.15 enhance job management and telemetry features

    Modified by: Senparc - 20261119
    Change description: v0.12.29 Localized administration, chat, and workflow surfaces

    Modified by: Senparc - 20261127
    Change description: v0.12.30 Added StartChatToolTask for admin-driven chat-tool runs with async task monitoring

    Modified by: Senparc - 20261129
    Change description: v1.0.0-preview.1 fix: align NeuChar dynamic API routes

    Modified by: Senparc - 20261203
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

    Modified by: Senparc - 20261204
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

----------------------------------------------------------------*/

using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;
using Senparc.Areas.Admin.ACL;
using Senparc.Areas.Admin.Domain.Models.DatabaseModel;
using Senparc.Xncf.NeuCharChat.Domain.Services;
using Senparc.Ncf.Core.Enums;
using Senparc.Ncf.XncfBase;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Senparc.Areas.Admin.Domain.Services;

/// <summary>
/// Represents the Neu Char Pivot Board Block.
/// </summary>
public sealed class NeuCharPivotBoardBlock
{
    public string Key { get; set; }
    public string ModuleUid { get; set; }
    public string FunctionKey { get; set; }
    public string FunctionName { get; set; }
    public string Title { get; set; }
    public string Summary { get; set; }
    public string Accent { get; set; }
    public List<string> ExposedParameters { get; set; } = new();
}

/// <summary>
/// Represents the Neu Char Pivot Board Service.
/// </summary>
public sealed class NeuCharPivotBoardService : BaseClientService<NeuCharPivotBoard>
{
    private static readonly HashSet<string> AllowedAccents = new(StringComparer.OrdinalIgnoreCase)
    {
        "blue", "green", "orange", "purple", "gray"
    };

    private readonly NeuCharPivotFunctionService _functionService;
    private readonly NeuCharChatAiService _aiService;
    private readonly NeuCharChatSessionService _sessionService;

    /// <summary>
    /// Initializes board persistence, Function catalog, AI generation, and session services.
    /// </summary>
    /// <param name="repository">The board repository.</param>
    /// <param name="serviceProvider">The base-service dependency provider.</param>
    /// <param name="functionService">The persisted Function service.</param>
    /// <param name="aiService">The AdminChat AI service.</param>
    /// <param name="sessionService">The temporary chat-session service.</param>
    public NeuCharPivotBoardService(
        INeuCharPivotBoardRepository repository,
        IServiceProvider serviceProvider,
        NeuCharPivotFunctionService functionService,
        NeuCharChatAiService aiService,
        NeuCharChatSessionService sessionService)
        : base(repository, serviceProvider)
    {
        _functionService = functionService;
        _aiService = aiService;
        _sessionService = sessionService;
    }

    #region Legacy section

    /// <summary>
    /// Loads the enabled board bound to a normalized page key.
    /// </summary>
    /// <param name="pageKey">The page key to resolve.</param>
    /// <returns>The enabled board, or <see langword="null"/>.</returns>
    public async Task<NeuCharPivotBoard> GetEnabledBoardByPageKeyAsync(
        string pageKey,
        int adminUserId)
    {
        var board = await GetObjectAsync(
            z => z.PageKey == NeuCharPivotBoard.NormalizePageKey(pageKey)
                && z.IsEnabled
                && z.AdminUserId == adminUserId)
            .ConfigureAwait(false);
        return board;
    }

    /// <summary>
    /// Creates and persists an enabled pivot board.
    /// </summary>
    /// <param name="name">The board display name.</param>
    /// <param name="pageKey">The page key bound to the board.</param>
    /// <param name="description">The board description.</param>
    /// <param name="columns">The requested column count.</param>
    /// <param name="adminUserId">The owning administrator identifier.</param>
    /// <returns>The persisted board.</returns>
    public async Task<NeuCharPivotBoard> CreateBoardAsync(
        string name,
        string pageKey,
        string description,
        int columns,
        int adminUserId)
    {
        var board = new NeuCharPivotBoard(pageKey, name, adminUserId);
        board.UpdateInfo(name, description, columns, true);
        await SaveObjectAsync(board).ConfigureAwait(false);
        return board;
    }

    /// <summary>
    /// Updates board metadata, optional page binding, and enabled state.
    /// </summary>
    /// <param name="boardId">The board identifier.</param>
    /// <param name="name">The board display name.</param>
    /// <param name="pageKey">Optional replacement page key.</param>
    /// <param name="description">The board description.</param>
    /// <param name="columns">The requested column count.</param>
    /// <param name="isEnabled">Whether the board should be enabled.</param>
    /// <returns>The updated board, or <see langword="null"/> when missing.</returns>
    public async Task<NeuCharPivotBoard> UpdateBoardAsync(
        int boardId,
        string name,
        string pageKey,
        string description,
        int columns,
        bool isEnabled,
        int adminUserId)
    {
        var board = await GetObjectAsync(
            z => z.Id == boardId && z.AdminUserId == adminUserId).ConfigureAwait(false);
        if (board == null)
        {
            return null;
        }
        board.UpdateInfo(name, description, columns, isEnabled);
        if (!string.IsNullOrWhiteSpace(pageKey))
        {
            board.RebindPage(pageKey);
        }
        await SaveObjectAsync(board).ConfigureAwait(false);
        return board;
    }

    /// <summary>Soft-deletes a board only when it belongs to the current administrator.</summary>
    public Task DeleteOwnedAsync(int boardId, int adminUserId) =>
        DeleteObjectAsync(z => z.Id == boardId && z.AdminUserId == adminUserId);

    #endregion

    #region Provit Block

    /// <summary>
    /// Stores the get block catalog.
    /// </summary>
    public async Task<List<NeuCharPivotBoardFunctionOption>> GetBlockCatalogAsync()
    {
        var functions = await _functionService.GetFullListAsync(
            z => z.Visible,
            z => z.Id,
            OrderingType.Ascending).ConfigureAwait(false);

        var registerList = XncfRegisterManager.RegisterList
            .Where(z => !string.IsNullOrWhiteSpace(z.Uid))
            .ToList();

        var groups = functions
            .GroupBy(z => z.ModuleUid, StringComparer.OrdinalIgnoreCase)
            .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .Select(group => new NeuCharPivotBoardFunctionOption
            {
                ModuleUid = group.Key,
                ModuleName = registerList.FirstOrDefault(z =>
                        string.Equals(z.Uid, group.Key, StringComparison.OrdinalIgnoreCase))?.Name
                    ?? group.Key,
                Functions = group
                    .OrderBy(z => z.Sort)
                    .Select(z => new NeuCharPivotBoardFunctionItem
                    {
                        FunctionKey = z.FunctionKey,
                        FunctionName = z.FunctionName,
                        Description = z.Description
                    })
                    .ToList()
            })
            .Where(group => group.Functions.Count > 0)
            .ToList();
        return groups;
    }

    /// <summary>
    /// Stores the get block availability.

    /// </summary>
    public async Task<IReadOnlyDictionary<string, bool>> GetBlockAvailabilityAsync(
        IEnumerable<NeuCharPivotBoardBlock> blocks)
    {
        var blockKeys = (blocks ?? Enumerable.Empty<NeuCharPivotBoardBlock>())
            .Select(block => GetBlockKey(block))
            .Where(key => key != "|")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (blockKeys.Count == 0)
        {
            return new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        }

        var functions = await _functionService.GetFullListAsync(
            z => true,
            z => z.Id,
            OrderingType.Ascending).ConfigureAwait(false);
        var functionKeys = functions
            .Select(function => GetBlockKey(function.ModuleUid, function.FunctionKey))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return blockKeys.ToDictionary(
            key => key,
            functionKeys.Contains,
            StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Builds a stable module/function key for a board block.
    /// </summary>
    /// <param name="block">The board block.</param>
    /// <returns>The trimmed composite key.</returns>
    public static string GetBlockKey(NeuCharPivotBoardBlock block) =>
        GetBlockKey(block?.ModuleUid, block?.FunctionKey);

    /// <summary>
    /// Builds a stable module/function key from its components.
    /// </summary>
    /// <param name="moduleUid">The module UID.</param>
    /// <param name="functionKey">The Function key.</param>
    /// <returns>The composite key.</returns>
    public static string GetBlockKey(string moduleUid, string functionKey) =>
        $"{moduleUid?.Trim()}|{functionKey?.Trim()}";

    /// <summary>
    /// Stores the set blocks.
    /// </summary>
    public async Task<(bool success, string message, NeuCharPivotBoard board)> SetBlocksAsync(
        int boardId,
        List<NeuCharPivotBoardBlock> blocks,
        int adminUserId)
    {
        var board = await GetObjectAsync(
            z => z.Id == boardId && z.AdminUserId == adminUserId).ConfigureAwait(false);
        if (board == null)
        {
            return (false, "面板不存在", null);
        }

        var allFunctions = await _functionService.GetFullListAsync(
            z => true,
            z => z.Id,
            OrderingType.Ascending).ConfigureAwait(false);
        var functionIndex = new Dictionary<string, NeuCharPivotFunction>(StringComparer.OrdinalIgnoreCase);
        foreach (var function in allFunctions)
        {
            functionIndex.TryAdd(
                $"{function.ModuleUid}|{function.FunctionKey}",
                function);
        }

        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var validated = new List<NeuCharPivotBoardBlock>();
        foreach (var block in blocks ?? new List<NeuCharPivotBoardBlock>())
        {
            if (string.IsNullOrWhiteSpace(block.ModuleUid) || string.IsNullOrWhiteSpace(block.FunctionKey))
            {
                return (false, "存在缺少模块或 Function 的块", null);
            }
            if (!functionIndex.TryGetValue(
                $"{block.ModuleUid}|{block.FunctionKey}",
                out var function))
            {
                return (false, $"模块 {block.ModuleUid} 下不存在 Function：{block.FunctionKey}", null);
            }
            var key = string.IsNullOrWhiteSpace(block.Key)
                ? $"block-{Guid.NewGuid():N}".Substring(0, 13)
                : block.Key.Trim();
            if (!seenKeys.Add(key))
            {
                key = $"block-{Guid.NewGuid():N}".Substring(0, 13);
            }
            validated.Add(new NeuCharPivotBoardBlock
            {
                Key = key,
                ModuleUid = function.ModuleUid,
                FunctionKey = function.FunctionKey,
                FunctionName = function.FunctionName,
                Title = string.IsNullOrWhiteSpace(block.Title) ? block.FunctionKey : block.Title.Trim(),
                Summary = block.Summary?.Trim() ?? string.Empty,
                Accent = AllowedAccents.Contains(block.Accent ?? string.Empty) ? block.Accent : "blue",
                ExposedParameters = (block.ExposedParameters ?? new List<string>())
                    .Where(z => !string.IsNullOrWhiteSpace(z))
                    .ToList()
            });
        }

        board.SetBlocks(JsonConvert.SerializeObject(validated));
        await SaveObjectAsync(board).ConfigureAwait(false);
        return (true, "ok", board);
    }

    /// <summary>
    /// Deserializes persisted board blocks, returning an empty list for blank or invalid JSON.
    /// </summary>
    /// <param name="blocksJson">The persisted blocks JSON.</param>
    /// <returns>The deserialized blocks.</returns>
    public static List<NeuCharPivotBoardBlock> DeserializeBlocks(string blocksJson)
    {
        if (string.IsNullOrWhiteSpace(blocksJson))
        {
            return new List<NeuCharPivotBoardBlock>();
        }
        try
        {
            return JsonConvert.DeserializeObject<List<NeuCharPivotBoardBlock>>(blocksJson)
                   ?? new List<NeuCharPivotBoardBlock>();
        }
        catch
        {
            return new List<NeuCharPivotBoardBlock>();
        }
    }

    #endregion

    #region Legacy section

    /// <summary>
    /// Stores the apply ai change.

    /// Stores the apply ai change.
    /// </summary>
    /// <summary>
    /// Generates a board change from a natural-language instruction, validates every
    /// selected Function against the catalog, and persists the accepted blocks.
    /// </summary>
    /// <param name="boardId">The board identifier.</param>
    /// <param name="instruction">The administrator's board-change instruction.</param>
    /// <param name="adminUserId">The administrator requesting the change.</param>
    /// <param name="cancellationToken">Token used to cancel AI and persistence operations.</param>
    /// <returns>Success flag, message, AI reply, and resulting board.</returns>
    public async Task<(bool success, string message, string aiReply, NeuCharPivotBoard board)> ApplyAiChangeAsync(
        int boardId,
        string instruction,
        int adminUserId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(instruction))
        {
            return (false, "请输入面板需求描述", string.Empty, null);
        }

        var board = await GetObjectAsync(
            z => z.Id == boardId && z.AdminUserId == adminUserId).ConfigureAwait(false);
        if (board == null)
        {
            return (false, "面板不存在", string.Empty, null);
        }

        var catalog = await GetBlockCatalogAsync().ConfigureAwait(false);
        var systemInstruction = BuildAiSystemInstruction(board, catalog);

        var session = await _sessionService.CreateSessionAsync(
            $"Pivot 面板 AI：{board.Name}", adminUserId).ConfigureAwait(false);

        try
        {
            var (response, _) = await _aiService.GenerateResponseAsync(
                    session.Id,
                    adminUserId,
                    instruction,
                    0,
                    null,
                    new NeuCharChatGenerationOptions
                    {
                        SystemInstructions = systemInstruction,
                        AllowFunctionInvocation = false,
                        MaxOutputTokens = 4000,
                        Temperature = 0.4f
                    }).ConfigureAwait(false);

            var parsed = ParseAiBoardJson(response, board, catalog);
            if (parsed == null)
            {
                return (false, "AI 返回的内容无法解析为面板配置，请换一种描述再试", response, board);
            }

            var (success, message, updated) = await SetBlocksAsync(
                board.Id,
                parsed.Blocks,
                adminUserId).ConfigureAwait(false);
            if (!success)
            {
                return (false, $"AI 生成的块未通过校验：{message}", response, board);
            }

            if (!string.IsNullOrWhiteSpace(parsed.Name) ||
                !string.IsNullOrWhiteSpace(parsed.Description) ||
                parsed.Columns > 0)
            {
                await UpdateBoardAsync(
                    board.Id,
                    parsed.Name ?? board.Name,
                    null,
                    parsed.Description ?? board.Description,
                    parsed.Columns,
                    board.IsEnabled,
                    adminUserId).ConfigureAwait(false);
                updated = await GetObjectAsync(
                    z => z.Id == board.Id && z.AdminUserId == adminUserId).ConfigureAwait(false);
            }

            return (true, "ok", response, updated ?? board);
        }
        finally
        {

            try
            {
                await _sessionService.DeleteSessionAsync(session.Id, adminUserId).ConfigureAwait(false);
            }
            catch
            {

            }
        }
    }

    /// <summary>
    /// Builds the constrained AI instruction containing the current board and allowed catalog.
    /// </summary>
    /// <param name="board">The current board.</param>
    /// <param name="catalog">The allowed Function catalog.</param>
    /// <returns>The system instruction text.</returns>
    private static string BuildAiSystemInstruction(
        NeuCharPivotBoard board,
        List<NeuCharPivotBoardFunctionOption> catalog)
    {
        var lines = new List<string>
        {
            "你是 NeuChar 后台的 Pivot 面板（Provit Panel）配置助手。",
            "用户会用自然语言描述希望面板包含哪些功能块（Provit Block），你需要基于【可用功能目录】生成或修改面板。",
            "只能使用目录中真实存在的 moduleUid 与 functionKey，严禁编造。",
            "只输出一个 JSON 对象，不要输出任何解释文字、markdown 代码块标记。",
            "JSON 结构：{\"name\":\"面板名称(可选)\",\"description\":\"面板说明(可选)\",\"columns\":列数(1-6,可选),\"blocks\":[{\"moduleUid\":\"...\",\"functionKey\":\"...\",\"title\":\"块标题\",\"summary\":\"一句话说明\",\"accent\":\"blue|green|orange|purple|gray\"}]}",
            "若用户只是要求修改/增删块，请输出修改后的完整 blocks 列表。"
        };

        if (board != null)
        {
            lines.Add($"当前面板：Name={board.Name}，PageKey={board.PageKey}，现有块：{board.BlocksJson}");
        }

        lines.Add("【可用功能目录】（moduleUid => functionKey: functionName）：");
        foreach (var group in catalog)
        {
            var functions = string.Join(", ", group.Functions.Select(z => $"{z.FunctionKey}: {z.FunctionName}"));
            lines.Add($"- {group.ModuleUid}（{group.ModuleName}）=> {functions}");
        }
        return string.Join("\n", lines);
    }

    private sealed class AiBoardProposal
    {
        public string Name { get; set; }
        public string Description { get; set; }
        public int Columns { get; set; }
        public List<NeuCharPivotBoardBlock> Blocks { get; set; } = new();
    }

    private sealed class AiBoardProposalBlock
    {
        public string ModuleUid { get; set; }
        public string FunctionKey { get; set; }
        public string Title { get; set; }
        public string Summary { get; set; }
        public string Accent { get; set; }
    }

    /// <summary>
    /// Parses AI JSON and removes blocks that are not present in the authoritative catalog.
    /// </summary>
    /// <param name="response">The AI response text.</param>
    /// <param name="board">The current board.</param>
    /// <param name="catalog">The authoritative Function catalog.</param>
    /// <returns>A validated proposal, or <see langword="null"/> when invalid.</returns>
    private static AiBoardProposal ParseAiBoardJson(
        string response,
        NeuCharPivotBoard board,
        List<NeuCharPivotBoardFunctionOption> catalog)
    {
        var json = ExtractJsonPayload(response);
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        AiBoardProposal proposal;
        try
        {
            proposal = JsonConvert.DeserializeObject<AiBoardProposal>(json);
        }
        catch
        {
            return null;
        }
        if (proposal == null || proposal.Blocks == null || proposal.Blocks.Count == 0)
        {
            return null;
        }


        var available = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var group in catalog)
        {
            foreach (var function in group.Functions)
            {
                available.Add($"{group.ModuleUid}|{function.FunctionKey}");
            }
        }

        var blocks = new List<NeuCharPivotBoardBlock>();
        foreach (var block in proposal.Blocks)
        {
            if (string.IsNullOrWhiteSpace(block.ModuleUid) || string.IsNullOrWhiteSpace(block.FunctionKey))
            {
                continue;
            }
            if (!available.Contains($"{block.ModuleUid}|{block.FunctionKey}"))
            {
                continue;
            }
            blocks.Add(new NeuCharPivotBoardBlock
            {
                ModuleUid = block.ModuleUid,
                FunctionKey = block.FunctionKey,
                Title = block.Title,
                Summary = block.Summary,
                Accent = block.Accent
            });
        }
        if (blocks.Count == 0)
        {
            return null;
        }

        return new AiBoardProposal
        {
            Name = proposal.Name,
            Description = proposal.Description,
            Columns = proposal.Columns,
            Blocks = blocks
        };
    }

    /// <summary>
    /// Extracts a JSON object from plain or fenced AI response text.
    /// </summary>
    /// <param name="response">The AI response text.</param>
    /// <returns>The object JSON, or <see langword="null"/> when no object is found.</returns>
    private static string ExtractJsonPayload(string response)
    {
        if (string.IsNullOrWhiteSpace(response))
        {
            return null;
        }
        var text = response.Trim();


        var fence = Regex.Match(text, @"```(?:json)?\s*([\s\S]*?)```", RegexOptions.IgnoreCase);
        if (fence.Success)
        {
            text = fence.Groups[1].Value.Trim();
        }


        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        if (start < 0 || end <= start)
        {
            return null;
        }
        return text.Substring(start, end - start + 1);
    }

    #endregion
}

/// <summary>
/// Represents the Neu Char Pivot Board Function Option.
/// </summary>
public sealed class NeuCharPivotBoardFunctionOption
{
    public string ModuleUid { get; set; }
    public string ModuleName { get; set; }
    public List<NeuCharPivotBoardFunctionItem> Functions { get; set; } = new();
}

/// <summary>
/// Represents the Neu Char Pivot Board Function Item.
/// </summary>
public sealed class NeuCharPivotBoardFunctionItem
{
    public string FunctionKey { get; set; }
    public string FunctionName { get; set; }
    public string Description { get; set; }
}
