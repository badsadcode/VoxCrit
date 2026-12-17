using VoxCrit.Spec;
using VoxCrit.Util;

namespace VoxCrit.Generation;

/// <summary>
/// Integer proportions of a humanoid in voxels, derived from the resolved spec.
/// All centred widths are even so the body is exactly symmetric around x = 0.
/// </summary>
public sealed class BodyLayout
{
    public int H;
    public int HeadH, HeadW, HeadD, NeckH, NeckW, NeckD;
    public int TorsoH, TorsoW, TorsoD, PelvisH, SpineH, ChestH;
    public int LegH, UpperLegH, LowerLegH, FootH, FootLen, LegW, LegD, LegGap;
    public int ArmW, ArmD, UpperArmH, LowerArmH, HandH;

    // Derived positions (voxel units)
    public int HipY => LegH;
    public int ShoulderY => LegH + TorsoH;
    public int NeckY => LegH + TorsoH;
    public int HeadY => LegH + TorsoH + NeckH;
    public int TopY => HeadY + HeadH;

    public static BodyLayout From(ResolvedSpec r)
    {
        var L = new BodyLayout();
        int H = L.H = r.Resolution;
        float headRatio = VMath.Lerp(0.13f, 0.30f, r.HeadSize);
        if (r.Head == "long") headRatio *= 1.12f;

        L.HeadH = VMath.Max(3, VMath.R(H * headRatio)); // 3 rows minimum: hair, eyes, chin
        L.NeckH = H >= 20 ? VMath.Max(1, VMath.R(H * 0.025f)) : 0;
        int rest = H - L.HeadH - L.NeckH;
        L.LegH = VMath.Max(3, VMath.R(rest * 0.56f));
        L.TorsoH = VMath.Max(3, rest - L.LegH);

        L.FootH = VMath.Max(1, VMath.R(H * 0.035f));
        L.LowerLegH = VMath.Max(1, VMath.R((L.LegH - L.FootH) * 0.5f));
        L.UpperLegH = VMath.Max(1, L.LegH - L.FootH - L.LowerLegH);

        L.PelvisH = VMath.Max(1, VMath.R(L.TorsoH * 0.3f));
        L.SpineH = VMath.Max(1, VMath.R(L.TorsoH * 0.3f));
        L.ChestH = VMath.Max(1, L.TorsoH - L.PelvisH - L.SpineH);

        L.TorsoW = VMath.RoundUpEven(VMath.Max(2, VMath.R(H * VMath.Lerp(0.20f, 0.29f, r.Build))));
        L.TorsoD = VMath.Max(1, VMath.R(H * VMath.Lerp(0.10f, 0.16f, r.Build)));

        L.LegGap = H >= 24 && L.TorsoW >= 6 ? 2 : 0;
        L.LegW = VMath.Max(1, (L.TorsoW - L.LegGap) / 2);
        L.LegD = VMath.Max(1, L.TorsoD - (H >= 24 ? 1 : 0));
        L.FootLen = L.LegD + VMath.Max(1, VMath.R(H * 0.04f));

        L.ArmW = VMath.Max(1, VMath.R(H * VMath.Lerp(0.06f, 0.085f, r.Build)));
        L.ArmD = VMath.Max(1, VMath.Min(L.ArmW, L.TorsoD));
        L.HandH = VMath.Max(1, VMath.R(H * 0.06f));
        int armLen = VMath.Max(3, VMath.R(H * 0.40f)); // shoulder to fingertip: hands reach the upper thigh
        L.UpperArmH = VMath.Max(1, VMath.R((armLen - L.HandH) * 0.5f));
        L.LowerArmH = VMath.Max(1, armLen - L.HandH - L.UpperArmH);

        float headWRatio = r.Head == "long" ? 0.8f : 0.9f;
        L.HeadW = VMath.RoundUpEven(VMath.Max(2, VMath.R(L.HeadH * headWRatio)));
        L.HeadD = VMath.Max(2, VMath.R(L.HeadH * 0.9f));
        L.NeckW = VMath.RoundUpEven(VMath.Max(2, VMath.R(L.HeadW * 0.5f)));
        L.NeckD = VMath.Max(1, VMath.R(L.HeadD * 0.5f));
        return L;
    }
}
