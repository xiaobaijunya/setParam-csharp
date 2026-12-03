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
}
