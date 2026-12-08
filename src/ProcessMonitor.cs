using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace AulaSocdSwitcher
{
    public class RuleEvaluation
    {
        // "EnableSocd" | "DisableSocd" | "KeepCurrent"
        public string DesiredAction { get; set; }
        public string MatchedProcess { get; set; }
        public HashSet<string> RunningRuleProcesses { get; set; }
    }

    public static class ProcessMonitor
    {
        public static RuleEvaluation Evaluate(AppConfig config)
        {
            var runningSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var matchedDisable = new List<string>();
            var matchedEnable = new List<string>();

            var allProcs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var p in Process.GetProcesses())
                {
                    try
                    {
                        allProcs.Add(p.ProcessName);
                    }
                    catch { }
                    finally
                    {
                        try { p.Dispose(); } catch { }
                    }
                }
            }
            catch { }

            if (config.ProcessRules != null)
            {
                foreach (var rule in config.ProcessRules)
                {
                    string norm = ProcessRule.NormalizeProcessName(rule.ProcessName);
                    if (string.IsNullOrEmpty(norm)) continue;

                    bool isRunning = allProcs.Contains(norm);
                    if (isRunning) runningSet.Add(norm);
                    if (!rule.Enabled || !isRunning) continue;

                    if (rule.Action == AppConfig.ACTION_DISABLE_SOCD)
                        matchedDisable.Add(norm);
                    else if (rule.Action == AppConfig.ACTION_ENABLE_SOCD)
                        matchedEnable.Add(norm);
                }
            }

            // Seguranca anti-VAC: qualquer regra ativa de DESATIVAR SOCD tem prioridade maxima
            if (matchedDisable.Count > 0)
            {
                return new RuleEvaluation
                {
                    DesiredAction = AppConfig.ACTION_DISABLE_SOCD,
                    MatchedProcess = matchedDisable[0] + ".exe",
                    RunningRuleProcesses = runningSet
                };
            }

            if (matchedEnable.Count > 0)
            {
                return new RuleEvaluation
                {
                    DesiredAction = AppConfig.ACTION_ENABLE_SOCD,
                    MatchedProcess = matchedEnable[0] + ".exe",
                    RunningRuleProcesses = runningSet
                };
            }

            string idle = string.IsNullOrEmpty(config.DefaultWhenIdle)
                ? AppConfig.ACTION_ENABLE_SOCD
                : config.DefaultWhenIdle;

            return new RuleEvaluation
            {
                DesiredAction = idle,
                MatchedProcess = "",
                RunningRuleProcesses = runningSet
            };
        }
    }
}
