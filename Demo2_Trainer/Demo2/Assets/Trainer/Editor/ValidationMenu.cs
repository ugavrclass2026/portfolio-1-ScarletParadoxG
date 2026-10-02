using System.IO;
using UnityEditor;
using UnityEngine;

namespace BattingTrainer.EditorTools
{
    public static class ValidationMenu
    {
        public static string ReportPath => Path.GetFullPath(Path.Combine(Application.dataPath, "../../VALIDATION.md"));

        [MenuItem("Batting Trainer/Run Physics Validation")]
        public static void Run()
        {
            PhysicsValidation.GameDt = Time.fixedDeltaTime;
            string report = PhysicsValidation.Run();
            File.WriteAllText(ReportPath, report);
            Debug.Log($"Physics validation written to {ReportPath}");
        }
    }
}
