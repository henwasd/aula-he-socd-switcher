using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace AulaSocdSwitcher
{
    public class AutomationDecision
    {
        public bool? DesiredSocd { get; set; }
        public string DesiredProfileId { get; set; }
        public string MatchedProcess { get; set; }
        public HashSet<string> RunningRuleProcesses { get; set; }
    }

    public static class AutomationService
    {
        public static AutomationDecision Evaluate(AppConfig config)
        {
            var allProcs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var p in Process.GetProcesses())
                {
                    try { allProcs.Add(p.ProcessName); }
                    catch { }
                    finally { try { p.Dispose(); } catch { } }
                }
            }
            catch { }

            return EvaluateFromProcessSet(config, allProcs);
        }

        public static AutomationDecision EvaluateFromProcessSet(AppConfig config, HashSet<string> runningProcesses)
        {
            var runningRuleSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var matchedDisable = new List<string>();
            var matchedEnable = new List<string>();
            var matchedProfiles = new List<ProcessRule>();

            if (config.ProcessRules != null)
            {
                foreach (var rule in config.ProcessRules)
                {
                    string norm = ProcessRule.NormalizeProcessName(rule.ProcessName);
                    if (string.IsNullOrEmpty(norm)) continue;

                    bool isRunning = runningProcesses != null && runningProcesses.Contains(norm);
                    if (isRunning) runningRuleSet.Add(norm);
                    if (!rule.Enabled || !isRunning) continue;

                    if (rule.Action == AppConfig.ACTION_DISABLE_SOCD)
                        matchedDisable.Add(norm);
                    else if (rule.Action == AppConfig.ACTION_APPLY_PROFILE)
                        matchedProfiles.Add(rule);
                    else if (rule.Action == AppConfig.ACTION_ENABLE_SOCD)
                        matchedEnable.Add(norm);
                }
            }

            string targetProfileId = !string.IsNullOrEmpty(config.ActiveProfileId) ? config.ActiveProfileId : "padrao";
            if (matchedProfiles.Count > 0 && !string.IsNullOrEmpty(matchedProfiles[0].ProfileId))
                targetProfileId = matchedProfiles[0].ProfileId;

            // Seguranca anti-VAC: DisableSocd TEM PRIORIDADE MAXIMA mesmo se outra regra ApplyProfile estiver ativa!
            if (matchedDisable.Count > 0)
            {
                return new AutomationDecision
                {
                    DesiredSocd = false,
                    DesiredProfileId = targetProfileId,
                    MatchedProcess = matchedDisable[0] + ".exe",
                    RunningRuleProcesses = runningRuleSet
                };
            }

            if (matchedProfiles.Count > 0)
            {
                bool? socd = matchedEnable.Count > 0 ? (bool?)true : null;
                return new AutomationDecision
                {
                    DesiredSocd = socd,
                    DesiredProfileId = targetProfileId,
                    MatchedProcess = ProcessRule.NormalizeProcessName(matchedProfiles[0].ProcessName) + ".exe",
                    RunningRuleProcesses = runningRuleSet
                };
            }

            if (matchedEnable.Count > 0)
            {
                return new AutomationDecision
                {
                    DesiredSocd = true,
                    DesiredProfileId = targetProfileId,
                    MatchedProcess = matchedEnable[0] + ".exe",
                    RunningRuleProcesses = runningRuleSet
                };
            }

            bool? idleSocd = null;
            if (config.DefaultWhenIdle == AppConfig.ACTION_ENABLE_SOCD) idleSocd = true;
            else if (config.DefaultWhenIdle == AppConfig.ACTION_DISABLE_SOCD) idleSocd = false;

            return new AutomationDecision
            {
                DesiredSocd = idleSocd,
                DesiredProfileId = config.ActiveProfileId,
                MatchedProcess = "",
                RunningRuleProcesses = runningRuleSet
            };
        }
    }
}
