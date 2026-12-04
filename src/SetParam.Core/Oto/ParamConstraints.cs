namespace SetParam.Core.Oto;

/// <summary>可拖动的参数种类。</summary>
public enum ParamKind
{
    S,
    O,
    P,
    C,
    E,
}

/// <summary>
/// 一行的参数（秒，绝对位置）。E 是绝对时间；<see cref="EIsRelativeToS"/> 表示 oto 里的 E&lt;0
/// （相对 S 的写法，右空白 = |E|）。默认约束下移动 S 时正记法的绝对右边界保持不动；
/// 负记法下右边界跟着 S 平移（相对长度不变），见 <see cref="ParamConstraints"/>。
/// </summary>
public readonly record struct ParamValues(
    double S,
    double O,
    double P,
    double C,
    double E,
    bool EIsRelativeToS = false);

/// <summary>参数挤压规则（对应旧版 <c>v(setS)</c>、<c>v(setP)</c>、<c>v(blankBroom)</c>、<c>v(minusO)</c>）。</summary>
public sealed class ParamConstraintOptions
{
    /// <summary>拖动 S 时是否同时移动同 wav 其它行（对应旧版 Alt-F1；单行约束里通常 false）。</summary>
    public bool ChangeOtherRows { get; init; }

    /// <summary>旧版 <c>v(setS)</c>：true = 改 S 数值时不动其它参数值（位置一起平移）。</summary>
    public bool MoveSMovesOthers { get; init; }

    /// <summary>旧版 <c>v(setP)</c>：true = 改 P 时保留相对关系（等价于一起平移）。</summary>
    public bool MovePMovesOthers { get; init; }

    /// <summary>
    /// 联动平移：拖动任意一根参数线，S/O/P/C/E 全部跟着平移（保持相对关系）。
    /// 对应用户要求的“自选一根线拖动，其他线跟着平移”和 setP=0 的效果。
    /// </summary>
    public bool LinkAllParams { get; init; }

    /// <summary>旧版 <c>v(blankBroom)</c>：true = 挤压其它参数；false = 被其它参数挡住。</summary>
    public bool PushOthers { get; init; } = true;

    /// <summary>旧版 <c>v(minusO)</c>：O 是否允许为负（在 S 左边）。</summary>
    public bool AllowNegativeO { get; init; }

    public double SoundLength { get; init; }

    /// <summary>整数毫秒模式：松手后把数值四舍五入到 1 ms。</summary>
    public bool IntegerMilliseconds { get; init; }
}

/// <summary>
/// 旧版 <c>setParam</c>（<c>source_proc-setParam.tcl:8386</c>）的参数约束部分。
/// 只做纯函数：输入当前值和目标值，输出约束后的值，不依赖 UI / 波形对象。
///
/// 已实现：S / E / O / P / C 的常规挤压（blankBroom 推或挡）、setS=0 的整体平移、
/// setP=0 的 P 拖动保持相对关系，以及 LinkAll 联动平移。
/// <para>
/// 记法（<see cref="ParamValues.EIsRelativeToS"/>）只影响“写回 oto 时用正数还是负数”，
/// 不影响约束：右边界 E 在 wav 里始终是绝对位置，拖 S / 拖 P 时它保持不动，
/// 只有 blankBroom 决定“S 越过 E 时推 E”还是“被 E 挡住”。写回时用哪个符号由该条目当前的值决定。
/// 所有分支最终都保证 <c>E &gt;= S</c>，不会产生会被读回成正记法的中间结果。
/// </para>
/// </summary>
public static class ParamConstraints
{
    public static ParamValues Apply(
        ParamValues values,
        ParamKind kind,
        double newSeconds,
        ParamConstraintOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var length = Math.Max(options.SoundLength, 0);

        // 旧版 setParam：只有 O 在 minusO 模式下允许负值，其余参数下界固定为 0。
        var lower = kind == ParamKind.O && options.AllowNegativeO ? -length : 0d;
        newSeconds = Math.Clamp(newSeconds, lower, length);

        var result = options.LinkAllParams
            ? LinkAll(values, kind, newSeconds, options, length)
            : kind switch
            {
                // 旧版默认 setS=1：S 移动时 C/P/O（相对 S 的偏移）跟着走，正 E（距末尾）保持不动。
                // 这正是“其它线跟随 S”，而不是把整块（含 E）刚性平移。
                ParamKind.S => MoveWholeS(values, newSeconds, length, options),
                ParamKind.E => MoveE(values, newSeconds, options, length),
                ParamKind.O => MoveO(values, newSeconds, options, length),
                ParamKind.P => MoveP(values, newSeconds, options, length),
                ParamKind.C => MoveC(values, newSeconds, length),
                _ => values,
            };

        // 所有分支（含 LinkAll）都在这里统一量化，LinkAll 不再提前 return。
        if (options.IntegerMilliseconds)
        {
            result = new ParamValues(
                RoundMilliseconds(result.S),
                RoundMilliseconds(result.O),
                RoundMilliseconds(result.P),
                RoundMilliseconds(result.C),
                RoundMilliseconds(result.E),
                result.EIsRelativeToS);
        }

        // 硬不变量：负记法（E<0 = 相对 S 的右空白）下右边界永远不能跑到 S 左边，
        // 否则写回时会算出正数 E，下一次读回被当成“距文件末尾”，右边界跳到文件末尾一侧。
        if (result.EIsRelativeToS && result.E < result.S)
        {
            result = result with { E = result.S };
        }

        return result;
    }

    /// <summary>四舍五入到 1 ms（用于整数毫秒模式）。</summary>
    public static double RoundMilliseconds(double seconds)
        => Math.Round(seconds * 1000d, MidpointRounding.AwayFromZero) / 1000d;

    private static ParamValues LinkAll(
        ParamValues v,
        ParamKind kind,
        double newSeconds,
        ParamConstraintOptions options,
        double length)
    {
        var current = kind switch
        {
            ParamKind.S => v.S,
            ParamKind.O => v.O,
            ParamKind.P => v.P,
            ParamKind.C => v.C,
            ParamKind.E => v.E,
            _ => v.S,
        };

        var delta = newSeconds - current;
        var lowest = Math.Min(v.S, Math.Min(v.P, Math.Min(v.C, v.E)));
        var highest = Math.Max(v.S, Math.Max(v.P, Math.Max(v.C, Math.Max(v.E, v.O))));

        // 只有 O 允许负下界（minusO）；S/P/C/E 一律不能拖到 0 以下。
        var oFloor = options.AllowNegativeO ? -length : 0d;
        delta = Math.Max(delta, -lowest);
        delta = Math.Max(delta, oFloor - v.O);
        delta = Math.Min(delta, length - highest);
        delta = Math.Max(delta, -length);

        return new ParamValues(
            Math.Clamp(v.S + delta, 0, length),
            Math.Clamp(v.O + delta, oFloor, length),
            Math.Clamp(v.P + delta, 0, length),
            Math.Clamp(v.C + delta, 0, length),
            Math.Clamp(v.E + delta, 0, length),
            v.EIsRelativeToS);
    }

    private static ParamValues MoveWholeS(
        ParamValues v,
        double newS,
        double length,
        ParamConstraintOptions options)
    {
        var oldS = v.S;

        // setS=0（MoveSMovesOthers=true）：其它数值不变，整块跟着 S 平移。
        // 这里 E 也一起平移；负 E 的原始数值（S-E 的偏移）保持不变，绝对右边界随块移动。
        if (options.MoveSMovesOthers)
        {
            var lowest = Math.Min(Math.Min(v.S, v.P), Math.Min(v.C, v.E));
            var highest = Math.Max(Math.Max(v.S, v.O), Math.Max(v.P, Math.Max(v.C, v.E)));
            var floor = options.AllowNegativeO ? -length : 0;
            var minDelta = Math.Max(-lowest, floor - v.O);
            var maxDelta = length - highest;
            var delta = Math.Clamp(newS, 0, length) - oldS;
            delta = Math.Clamp(delta, Math.Min(minDelta, maxDelta), Math.Max(minDelta, maxDelta));

            return v with
            {
                S = Math.Clamp(v.S + delta, 0, length),
                C = Math.Clamp(v.C + delta, 0, length),
                P = Math.Clamp(v.P + delta, 0, length),
                O = Math.Clamp(v.O + delta, floor, length),
                E = Math.Clamp(v.E + delta, 0, length),
            };
        }

        // setS=1（默认）：其它参数在 wav 里的绝对位置不变，只重算数值。
        var target = Math.Clamp(newS, 0, length);
        var e = Math.Clamp(v.E, 0, length);
        var o = v.O;
        var p = v.P;
        var c = v.C;
        var constrainO = !options.AllowNegativeO;

        if (options.PushOthers)
        {
            // blankBroom=true：旧版逐个比较 S 与参数值，S 越过谁就把谁推到 S，
            // 不区分该参数原本在旧 S 的左边还是右边（source_proc-setParam.tcl:8515）。
            if (constrainO && target > o) o = target;
            if (target > p) p = target;
            if (target > c) c = target;

            // 右边界（E）在 wav 里是绝对位置，两种记法都一样：S 越过它时把它推到 S。
            // 负记法（E = 相对 S 的右空白）写回时数值会随之变小，而不是保持原值。
            if (target > e) e = target;
        }
        else
        {
            // blankBroom=false：被右侧最近的参数挡住（同样不按旧 S 过滤）。
            var limit = target;
            if (constrainO) limit = Math.Min(limit, o);
            limit = Math.Min(limit, p);
            limit = Math.Min(limit, c);

            // 负记法的右边界永远在 S 右侧（相对长度），不该反过来挡住 S。
            limit = Math.Min(limit, e);
            target = Math.Clamp(limit, 0, length);
        }

        return v with { S = target, O = o, P = p, C = c, E = e };
    }

    private static ParamValues MoveE(ParamValues v, double newE, ParamConstraintOptions options, double length)
    {
        var e = Math.Min(newE, length);

        if (options.PushOthers)
        {
            if (v.S > e) v = v with { S = e };
            if (v.C > e) v = v with { C = e };
            if (v.P > e) v = v with { P = e };
            if (v.O > e) v = v with { O = e };
        }
        else
        {
            e = Math.Max(e, v.S);
            e = Math.Max(e, v.C);
            e = Math.Max(e, v.P);
            e = Math.Max(e, v.O);
        }

        return v with { E = Math.Clamp(e, 0, length) };
    }

    private static ParamValues MoveO(ParamValues v, double newO, ParamConstraintOptions options, double length)
    {
        var o = Math.Clamp(newO, options.AllowNegativeO ? -length : 0, length);

        // 与旧版相同的 elseif 顺序：先看 S，再看 C，再看 E。
        if (!options.AllowNegativeO && o < v.S)
        {
            o = v.S;
        }
        else if (o > v.C)
        {
            o = v.C;
        }
        else if (o > v.E)
        {
            o = v.E;
        }
        else if (o > length)
        {
            o = length;
        }

        return v with { O = Math.Clamp(o, options.AllowNegativeO ? -length : 0, length) };
    }

    private static ParamValues MoveP(ParamValues v, double newP, ParamConstraintOptions options, double length)
    {
        if (options.MovePMovesOthers)
        {
            // 旧版 setP=0（source_proc-setParam.tcl:8442）：」其他参数也一起移动，保持相对位置关系」
            // 整块平移 —— 右边界 E 也必须跟着 P 走（用户实测：不跟随时右线不移动）。
            // 负记法下 E 是相对 S 的量，整块平移后写回数值不变；正记法下数值按 -(diff) 变化。
            var diff = newP - v.P;
            var lowest = Math.Min(v.S, Math.Min(v.P, Math.Min(v.C, v.E)));
            var highest = Math.Max(v.E, Math.Max(v.P, Math.Max(v.C, v.O)));
            var oFloorBlock = options.AllowNegativeO ? -length : 0d;

            // 整块必须留在 [0, length] 内；O 另有负下界。
            var minDiff = Math.Max(-lowest, oFloorBlock - v.O);
            var maxDiff = length - highest;
            diff = Math.Clamp(diff, minDiff, maxDiff);

            return new ParamValues(
                Math.Clamp(v.S + diff, 0, length),
                Math.Clamp(v.O + diff, oFloorBlock, length),
                Math.Clamp(v.P + diff, 0, length),
                Math.Clamp(v.C + diff, 0, length),
                Math.Clamp(v.E + diff, 0, length),
                v.EIsRelativeToS);
        }

        var p = Math.Clamp(newP, 0, length);

        if (p < v.S)
        {
            p = v.S;
        }
        else if (p > v.C)
        {
            p = v.C;
        }
        else if (p > v.E)
        {
            p = v.E;
        }
        else if (p > length)
        {
            p = length;
        }

        return v with { P = Math.Clamp(p, 0, length) };
    }

    private static ParamValues MoveC(ParamValues v, double newC, double length)
    {
        var c = Math.Clamp(newC, 0, length);

        // C 不能小于 S/P/O。
        c = Math.Max(c, v.S);
        c = Math.Max(c, v.P);
        c = Math.Max(c, v.O);

        if (c > v.E)
        {
            c = v.E;
        }
        else if (c > length)
        {
            c = length;
        }

        return v with { C = Math.Clamp(c, 0, length) };
    }
}
