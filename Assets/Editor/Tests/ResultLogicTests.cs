using System.Collections.Generic;
using NUnit.Framework;
using PostureCheck;
using Sign = PostureCheck.ResultLogic.Sign;
using Outcome = PostureCheck.ResultLogic.Outcome;

/// <summary>The result rules (step 3.1). Run from Window > General > Test Runner > EditMode.</summary>
public class ResultLogicTests
{
    // Fixed thresholds so the tests do not depend on config.json.
    static AppConfig.ThresholdSettings T() => new()
    {
        shoulderTiltDeg = 3f,
        hipTiltDeg = 3f,
        kneeMinDeg = -8f,
        kneeMaxDeg = 8f,
        headForwardMaxDeg = 20f,
        footAngleMinDeg = -5f,
        footAngleMaxDeg = 20f,
    };

    /// <summary>Every value measured and well inside its range.</summary>
    static Dictionary<MeasureKind, MeasureValue> AllGood() => new()
    {
        [MeasureKind.ShoulderTilt] = MeasureValue.Of(1f),
        [MeasureKind.HipTilt] = MeasureValue.Of(-1f),
        [MeasureKind.KneeLeft] = MeasureValue.Of(2f),
        [MeasureKind.KneeRight] = MeasureValue.Of(-2f),
        [MeasureKind.HeadForward] = MeasureValue.Of(5f),
        [MeasureKind.FootLeft] = MeasureValue.Of(8f),
        [MeasureKind.FootRight] = MeasureValue.Of(10f),
    };

    static ResultLogic.CheckResult Eval(Dictionary<MeasureKind, MeasureValue> v) => ResultLogic.Evaluate(v, T());

    [Test]
    public void AllInRange_LooksGood()
    {
        var r = Eval(AllGood());
        Assert.AreEqual(Outcome.LooksGood, r.outcome);
        Assert.IsEmpty(r.findings);
        Assert.IsEmpty(r.notMeasured);
        Assert.AreEqual("result.good", r.HeadlineLine);
    }

    [Test]
    public void ValueAtThreshold_IsNotFlagged()
    {
        var v = AllGood();
        v[MeasureKind.ShoulderTilt] = MeasureValue.Of(3f);
        v[MeasureKind.KneeLeft] = MeasureValue.Of(8f);
        v[MeasureKind.HeadForward] = MeasureValue.Of(20f);
        Assert.AreEqual(Outcome.LooksGood, Eval(v).outcome);
    }

    [TestCase(MeasureKind.ShoulderTilt, 3.5f, Sign.ShoulderTilt, "sign.ShoulderTilt")]
    [TestCase(MeasureKind.ShoulderTilt, -4f, Sign.ShoulderTilt, "sign.ShoulderTilt")]
    [TestCase(MeasureKind.HipTilt, -3.2f, Sign.HipTilt, "sign.HipTilt")]
    [TestCase(MeasureKind.KneeLeft, 10f, Sign.Knees, "sign.KneesIn")]
    [TestCase(MeasureKind.KneeRight, -12f, Sign.Knees, "sign.KneesOut")]
    [TestCase(MeasureKind.HeadForward, 25f, Sign.HeadForward, "sign.HeadForward")]
    [TestCase(MeasureKind.FootLeft, 25f, Sign.Feet, "sign.FeetOut")]
    [TestCase(MeasureKind.FootRight, -9f, Sign.Feet, "sign.FeetIn")]
    public void OneValueOut_FlagsItsSign(MeasureKind kind, float value, Sign sign, string line)
    {
        var v = AllGood();
        v[kind] = MeasureValue.Of(value);
        var r = Eval(v);
        Assert.AreEqual(Outcome.SignsFound, r.outcome);
        Assert.AreEqual("result.signs", r.HeadlineLine);
        Assert.AreEqual(1, r.findings.Count);
        Assert.AreEqual(sign, r.findings[0].sign);
        Assert.AreEqual(line, r.findings[0].line);
    }

    [Test]
    public void HeadBackwards_IsNotFlagged()
    {
        var v = AllGood();
        v[MeasureKind.HeadForward] = MeasureValue.Of(-30f);
        Assert.AreEqual(Outcome.LooksGood, Eval(v).outcome);
    }

    [Test]
    public void BothKneesOut_CountAsOneSign_DescribedByTheWorseSide()
    {
        var v = AllGood();
        v[MeasureKind.KneeLeft] = MeasureValue.Of(9f);    // 1° past the knock-knee limit
        v[MeasureKind.KneeRight] = MeasureValue.Of(-14f); // 6° past the bow-leg limit
        var r = Eval(v);
        Assert.AreEqual(1, r.findings.Count);
        Assert.AreEqual("sign.KneesOut", r.findings[0].line);
    }

    [Test]
    public void SeveralSigns_KeepTheParentOrder()
    {
        var v = AllGood();
        v[MeasureKind.FootRight] = MeasureValue.Of(30f);
        v[MeasureKind.ShoulderTilt] = MeasureValue.Of(5f);
        v[MeasureKind.HeadForward] = MeasureValue.Of(30f);
        var r = Eval(v);
        CollectionAssert.AreEqual(new[] { Sign.ShoulderTilt, Sign.HeadForward, Sign.Feet },
                                  r.findings.ConvertAll(f => f.sign));
    }

    [Test]
    public void SomethingNotMeasured_NoFlags_IsIncompleteNotGood()
    {
        var v = AllGood();
        v[MeasureKind.HeadForward] = MeasureValue.CouldNotMeasure;
        var r = Eval(v);
        Assert.AreEqual(Outcome.Incomplete, r.outcome);
        Assert.AreEqual("result.incomplete", r.HeadlineLine);
        CollectionAssert.AreEqual(new[] { Sign.HeadForward }, r.notMeasured);
    }

    [Test]
    public void OneSideOfAPair_IsEnoughToMeasureTheSign()
    {
        var v = AllGood();
        v[MeasureKind.FootLeft] = MeasureValue.CouldNotMeasure;
        var r = Eval(v);
        Assert.AreEqual(Outcome.LooksGood, r.outcome);
        Assert.IsEmpty(r.notMeasured);
    }

    [Test]
    public void MissingEntries_CountAsNotMeasured()
    {
        var v = AllGood();
        v.Remove(MeasureKind.FootLeft);
        v.Remove(MeasureKind.FootRight);
        var r = Eval(v);
        Assert.AreEqual(Outcome.Incomplete, r.outcome);
        CollectionAssert.AreEqual(new[] { Sign.Feet }, r.notMeasured);
    }

    [Test]
    public void FlagsWin_OverNotMeasured()
    {
        var v = AllGood();
        v[MeasureKind.HeadForward] = MeasureValue.CouldNotMeasure;
        v[MeasureKind.HipTilt] = MeasureValue.Of(6f);
        var r = Eval(v);
        Assert.AreEqual(Outcome.SignsFound, r.outcome);
        CollectionAssert.AreEqual(new[] { Sign.HeadForward }, r.notMeasured);
    }

    [Test]
    public void NothingMeasured_IsIncomplete()
    {
        var r = ResultLogic.Evaluate(new Dictionary<MeasureKind, MeasureValue>(), T());
        Assert.AreEqual(Outcome.Incomplete, r.outcome);
        Assert.AreEqual(ResultLogic.Signs.Length, r.notMeasured.Count);
        Assert.AreEqual(Outcome.Incomplete, ResultLogic.Evaluate(null, T()).outcome);
    }

    [Test]
    public void FinishedEarly_FeetNotChecked_StillLooksGood()
    {
        var v = AllGood();
        v.Remove(MeasureKind.FootLeft);
        v.Remove(MeasureKind.FootRight);
        var r = ResultLogic.Evaluate(v, T(), new[] { Sign.Feet });
        Assert.AreEqual(Outcome.LooksGood, r.outcome);
        Assert.IsEmpty(r.notMeasured);
        CollectionAssert.AreEqual(new[] { Sign.Feet }, r.notChecked);
        Assert.AreEqual("result.goodPartial", r.HeadlineLine);
    }

    [Test]
    public void NotChecked_DoesNotHideOtherMissingValues()
    {
        var v = AllGood();
        v.Remove(MeasureKind.FootLeft);
        v.Remove(MeasureKind.FootRight);
        v[MeasureKind.HeadForward] = MeasureValue.CouldNotMeasure;
        var r = ResultLogic.Evaluate(v, T(), new[] { Sign.Feet });
        Assert.AreEqual(Outcome.Incomplete, r.outcome);
        CollectionAssert.AreEqual(new[] { Sign.HeadForward }, r.notMeasured);
        CollectionAssert.AreEqual(new[] { Sign.Feet }, r.notChecked);
    }
}
