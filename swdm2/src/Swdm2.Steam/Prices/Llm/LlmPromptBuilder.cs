// SN-9 LLM prompt 构建器（设计 §6 prompt 三铁律 + 输出 JSON 契约）。
// 三铁律（prompt 里逐条写明，测试可断言）：
//  ① 只陈述可验证的事实数值，金额必带币种（ISO 4217 三字母）；
//  ② 不知道就输出 "unknown"，禁止推断/脑补/沿用历史记忆补全；
//  ③ 必带 sources（来源列表）与 knowledge_cutoff（知识截止）。
namespace Swdm2.Steam.Prices;

using System;
using System.Globalization;
using Swdm2.Core.Domain;

/// <summary>
/// 构建 LLM 价格查询的 system/user prompt（零密钥、零隐私：只含游戏名与 AppId）。
/// </summary>
internal static class LlmPromptBuilder
{
    /// <summary>输出 JSON schema 契约（prompt 与解析端 LlmPriceFact 同形）。</summary>
    private const string OutputContract =
        """
        {
          "current": {"amount": <number>, "currency": "<ISO4217>"} | "unknown",
          "historical_low": {"amount": <number>, "currency": "<ISO4217>"} | "unknown",
          "confidence": "high" | "medium" | "low" | "none",
          "sources": ["<来源1>", "<来源2>"],
          "knowledge_cutoff": "<YYYY-MM>"
        }
        """;

    /// <summary>
    /// system prompt：角色 + 三铁律 + 输出契约 + 币种范围（CNY 优先）。
    /// </summary>
    internal static string BuildSystemPrompt() =>
        """
        你是游戏价格查询助手。只回答你确知的事实，不猜测、不推断、不补全缺失数据。
        【规则1】只陈述可验证的事实数值，任何金额必须带 ISO 4217 三字母币种（如 CNY/USD）。
        【规则2】不知道的字段输出 "unknown"，禁止用记忆/推测/相邻商品信息补全。
        【规则3】回答必须带 sources（你依据的来源列表，可为空数组）与 knowledge_cutoff（你的知识截止，YYYY-MM）。
        【输出】只输出下面的 JSON 对象，不要输出任何其他文字：
        """ + "\n" + OutputContract + "\n" +
        "金额单位为元的数值（例如 36.5 表示 36.5 元）。prefer CNY（人民币）；" +
        "只在你确知美元价格而不知人民币价格时才用 USD。\n";

    /// <summary>
    /// user prompt：目标游戏（AppId + 标题，标题可空）+ 当前日期（供模型定位"当前"）。
    /// </summary>
    internal static string BuildUserPrompt(AppId appId, string? title, DateTime utcNow) =>
        string.Format(
            CultureInfo.InvariantCulture,
            "查询 Steam 游戏 AppId={0}（{1}）的：当前售价 current 与历史最低价 historical_low。"
            + "当前日期（UTC）：{2:yyyy-MM-dd}。按规则输出 JSON。",
            appId.Value,
            string.IsNullOrWhiteSpace(title) ? "标题未知" : title,
            utcNow);
}
