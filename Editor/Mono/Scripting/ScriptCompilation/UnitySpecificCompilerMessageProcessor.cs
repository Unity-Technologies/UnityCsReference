// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System.Text.RegularExpressions;
using UnityEditor.Scripting.Compilers;

namespace UnityEditor.Scripting.ScriptCompilation
{
    static class UnitySpecificCompilerMessages
    {
        public static void AugmentMessagesInCompilationErrorsWithUnitySpecificAdvice(CompilerMessage[] messages)
        {
            for (int i = 0; i != messages.Length; i++)
            {
                //we only postprocess errors
                if (messages[i].type != CompilerMessageType.Error)
                    continue;

                ModuleReferenceErrorProcessor.PostProcess(ref messages[i]);
                DeterministicAssemblyVersionErrorProcessor.PostProcess(ref messages[i]);
                CyclicAssemblyReferencesErrorProcessor.PostProcess(ref messages[i]);
            }
        }

        // For compilers that report the error code apart from the message text
        public static string AugmentErrorWithUnitySpecificAdvice(string code, string message)
        {
            if (code == "CS1069" || code == "CS1070")
                return ModuleReferenceErrorProcessor.AddEnableModuleAdvice(message);
            return message;
        }

        internal class ModuleReferenceErrorProcessor
        {
            static readonly Regex messageRegex = new Regex("[`']UnityEngine.(\\w*)Module,", RegexOptions.Compiled);

            private static string GetNiceDisplayNameForModule(string name)
            {
                for (int i = 1; i < name.Length; i++)
                    if (char.IsLower(name[i - 1]) && !char.IsLower(name[i]))
                    {
                        name = name.Insert(i, " ");
                        i++;
                    }

                return name;
            }

            public static void PostProcess(ref CompilerMessage message)
            {
                if (!(message.message.Contains("CS1069") || message.message.Contains("CS1070")))
                    return;

                message.message = AddEnableModuleAdvice(message.message);
            }

            public static string AddEnableModuleAdvice(string message)
            {
                var match = messageRegex.Match(message);
                if (!match.Success)
                    return message;

                var index = message.IndexOf("Consider adding a reference to that assembly.");
                if (index != -1)
                    message = message.Substring(0, index);

                var moduleName = match.Groups[1].Value;
                return message + $"Enable the built in package '{GetNiceDisplayNameForModule(moduleName)}' in the Package Manager window to fix this error.";
            }
        }

        internal static class DeterministicAssemblyVersionErrorProcessor
        {
            public static void PostProcess(ref CompilerMessage message)
            {
                if (message.message.Contains("CS8357"))
                    message.message = $"Deterministic compilation failed. You can disable Deterministic builds in Player Settings\n{message.message}";
            }
        }

        internal static class CyclicAssemblyReferencesErrorProcessor
        {
            public static void PostProcess(ref CompilerMessage message)
            {
                int cyclickDependencyMessageStart = message.message.IndexOf("One or more cyclic dependencies detected between assemblies");
                if (cyclickDependencyMessageStart >= 0)
                {
                    int cyclickDependencyMessageEnd = message.message.IndexOf(System.Environment.NewLine, cyclickDependencyMessageStart);
                    if (cyclickDependencyMessageEnd >= 0)
                        message.message = message.message.Substring(cyclickDependencyMessageStart, cyclickDependencyMessageEnd - cyclickDependencyMessageStart);
                    else
                        message.message = message.message.Substring(cyclickDependencyMessageStart);
                }
            }
        }


    }
}
