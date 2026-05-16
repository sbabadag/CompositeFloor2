using System;
using EU_CompositeFloor.Core.Design;
using EU_CompositeFloor.Core.Models;

namespace DesignTestRunner
{
    internal static class Program
    {
        private static int _failures;

        private static void Main()
        {
            Console.WriteLine("EU Composite Floor — design engine tests");
            Console.WriteLine(new string('=', 50));

            Test_Ipe450_CompositeResistance();
            Test_HighMoment_Fails();
            Test_PickBestSection();
            Test_ProfileClassifier();
            Test_ValueParser();

            Console.WriteLine(new string('=', 50));
            if (_failures == 0)
            {
                Console.WriteLine("ALL TESTS PASSED");
                Environment.Exit(0);
            }

            Console.WriteLine($"FAILED: {_failures} test(s)");
            Environment.Exit(1);
        }

        private static void Test_Ipe450_CompositeResistance()
        {
            var engine = new CompositeFloorDesignEngine();
            var input = BaseInput();
            input.ProfileName = "IPE450";
            input.ProfileFamily = EuropeanProfileFamily.IPE;

            var result = engine.Design(input);
            Assert("IPE450 resistance > 0", result.MomentResistanceKnm > 0);
            Assert("IPE450 eta > 0", result.DegreeOfShearConnection > 0);
        }

        private static void Test_HighMoment_Fails()
        {
            var engine = new CompositeFloorDesignEngine();
            var input = BaseInput();
            input.ProfileName = "IPE200";
            input.ProfileFamily = EuropeanProfileFamily.IPE;
            input.AppliedMomentKnm = 5000;

            var result = engine.Design(input);
            Assert("High moment fails", !result.Passed);
            Assert("Bending failure listed", result.Failures != null && System.Linq.Enumerable.Contains(result.Failures, "Bending resistance"));
        }

        private static void Test_PickBestSection()
        {
            var engine = new CompositeFloorDesignEngine();
            var input = BaseInput();
            input.Mode = CompositeDesignMode.PickBestSection;
            input.AppliedMomentKnm = 350;

            var result = engine.PickBestSection(input, new[]
            {
                new SteelProfileInfo { Name = "IPE200", Family = EuropeanProfileFamily.IPE, DatabaseName = "EUpro" },
                new SteelProfileInfo { Name = "IPE450", Family = EuropeanProfileFamily.IPE, DatabaseName = "EUpro" },
                new SteelProfileInfo { Name = "IPE600", Family = EuropeanProfileFamily.IPE, DatabaseName = "EUpro" }
            });

            Assert("Pick best passes", result.Passed);
            Assert("Pick best not IPE200", result.ProfileName != "IPE200");
        }

        private static void Test_ProfileClassifier()
        {
            Assert("IPE300", EuropeanProfileClassifier.ClassifyProfile("IPE 300") == EuropeanProfileFamily.IPE);
            Assert("HEB400", EuropeanProfileClassifier.ClassifyProfile("HEB400") == EuropeanProfileFamily.HEB);
            Assert("W8 rejected", EuropeanProfileClassifier.ClassifyProfile("W8X67") == null);
        }

        private static void Test_ValueParser()
        {
            Assert("length", Math.Abs(DesignValueParser.ParseLengthToMm("6,00 m") - 6000) < 1);
            Assert("moment", Math.Abs(DesignValueParser.ParseMomentToKnm("142 kN·m") - 142) < 1);
        }

        private static CompositeDesignInput BaseInput()
        {
            return new CompositeDesignInput
            {
                SpanMm = 6000,
                EffectiveSlabWidthMm = 1500,
                ConcreteSlabThicknessMm = 160,
                SteelGrade = "S275",
                ConcreteGrade = "C30/37",
                ConcreteStrengthMpa = 30,
                ShearStudDiameterMm = 19,
                ShearStudSpacingMm = 200,
                AppliedMomentKnm = 280,
                AppliedShearKn = 120,
                AppliedDeflectionMm = 8,
                UseCompositeAction = true,
                Mode = CompositeDesignMode.DesignComposite
            };
        }

        private static void Assert(string name, bool condition)
        {
            if (condition)
            {
                Console.WriteLine($"  PASS  {name}");
                return;
            }

            Console.WriteLine($"  FAIL  {name}");
            _failures++;
        }
    }
}
