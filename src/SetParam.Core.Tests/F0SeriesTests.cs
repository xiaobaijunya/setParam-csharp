using SetParam.Core.Audio;
using SetParam.Core.Dsp;
using Xunit;
namespace SetParam.Core.Tests;
public sealed class F0SeriesTests {
 [Fact] public void Series_FindsSine() {
  int sr=44100; int n=sr; var s=new float[n];
  for(int i=0;i<n;i++) s[i]=(float)(10000*Math.Sin(2*Math.PI*261.63*i/sr));
  var wav=new WavData(sr,1,n,s,WavEncoding.Lin16);
  var v=PitchRenderer.EstimateF0Series(wav,0.01,0.01);
  Assert.Contains(v, x=>x>200 && x<320);
 }

 [Fact] public void Series_MatchesSineWithinEachExplicitAnalysisRange() {
  int sr=44100; int n=sr; var s=new float[n];
  for(int i=0;i<n;i++) s[i]=(float)(10000*Math.Sin(2*Math.PI*300*i/sr));
  var wav=new WavData(sr,1,n,s,WavEncoding.Lin16);

  // 旧版 f0(min)/f0(max) 是提取范围（proc-setParam.tcl:7952-7954）。
  var wide=PitchRenderer.EstimateF0Series(wav,0.01,0.02,"pYIN",60,800);
  var wideVoiced=wide.Where(x=>x>0).ToArray();
  Assert.NotEmpty(wideVoiced);
  Assert.All(wideVoiced, hz=>Assert.InRange(hz,60*0.95,800*1.05));

  var narrow=PitchRenderer.EstimateF0Series(wav,0.01,0.02,"pYIN",200,400);
  var narrowVoiced=narrow.Where(x=>x>0).ToArray();
  Assert.NotEmpty(narrowVoiced);
  Assert.All(narrowVoiced, hz=>Assert.InRange(hz,200*0.95,400*1.05));

  // AMDF 分支同样必须使用这对范围。
  var amdf=PitchRenderer.EstimateF0Series(wav,0.01,0.02,"AMDF",200,400);
  var amdfVoiced=amdf.Where(x=>x>0).ToArray();
  Assert.NotEmpty(amdfVoiced);
  Assert.All(amdfVoiced, hz=>Assert.InRange(hz,200*0.95,400*1.05));
 }

 [Fact] public void Series_ExcludesFundamentalOutsideRange() {
  int sr=44100; int n=sr; var s=new float[n];
  for(int i=0;i<n;i++) s[i]=(float)(10000*Math.Sin(2*Math.PI*100*i/sr));
  var wav=new WavData(sr,1,n,s,WavEncoding.Lin16);

  Assert.Contains(PitchRenderer.EstimateF0Series(wav,0.01,0.02,"pYIN",60,800), x=>x>0);
  Assert.All(PitchRenderer.EstimateF0Series(wav,0.01,0.02,"pYIN",200,400), hz=>Assert.Equal(0,hz));
 }

 [Fact] public void Series_SanityClampsInvalidRangeWithoutThrowing() {
  static WavData Sine(double hz) {
   int sr=44100; int n=sr; var s=new float[n];
   for(int i=0;i<n;i++) s[i]=(float)(10000*Math.Sin(2*Math.PI*hz*i/sr));
   return new WavData(sr,1,n,s,WavEncoding.Lin16);
  }

  // 上限 < 下限：clamp 成 500..1000（min*2），700Hz 仍可检出。
  var inverted=PitchRenderer.EstimateF0Series(Sine(700),0.01,0.02,"pYIN",500,100);
  var invertedVoiced=inverted.Where(x=>x>0).ToArray();
  Assert.NotEmpty(invertedVoiced);
  Assert.All(invertedVoiced, hz=>Assert.InRange(hz,500*0.95,1000*1.05));

  // 低于 20Hz / 超过 Nyquist：clamp 到 20..(sr/2)，300Hz 仍可检出。
  var outOfBounds=PitchRenderer.EstimateF0Series(Sine(300),0.01,0.02,"pYIN",-10,1e9);
  var outOfBoundsVoiced=outOfBounds.Where(x=>x>0).ToArray();
  Assert.NotEmpty(outOfBoundsVoiced);
  Assert.All(outOfBoundsVoiced, hz=>Assert.InRange(hz,20,44100/2.0));
 }
}
