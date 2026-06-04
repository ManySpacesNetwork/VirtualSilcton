using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UXF;

[RequireComponent(typeof(PointingScript_Standalone))]
public class PointingTracker : Tracker
{
    public override string MeasurementDescriptor => "angles";

    public override IEnumerable<string> CustomHeader => new string[] { "pointingDiamondIndex", "facingDiamondIndex", "targetBuildingIndex", "pointingAngle" };

    protected override UXFDataRow GetCurrentValues()
    {
        PointingScript_Standalone pss = GetComponent<PointingScript_Standalone>();

        var row = new UXFDataRow()
        {
            ("pointingDiamondIndex", pss.pointingDiamondIndex),
            ("facingDiamondIndex", pss.facingDiamondIndex),
            ("targetBuildingIndex", pss.targetBuildingIndex),
            ("pointingAngle", pss.pointingAngle),
        };

        return row;
    }

}
