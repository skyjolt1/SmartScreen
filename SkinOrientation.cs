namespace SmartScreen;
internal static class SkinOrientation
{
    // Geometry is adapted before rendering and before physical dirty-region mapping.
    // The source skin is never modified, so repeated rotations cannot accumulate rounding.
    internal static Skin Adapt(Skin source,int angle,bool fit=false){
        int width=ScreenRotation.Landscape(angle)?480:320,height=ScreenRotation.Landscape(angle)?320:480;
        if(source.Width==width&&source.Height==height)return source;
        double sx=width/(double)source.Width,sy=height/(double)source.Height;
        double scale=Math.Min(sx,sy);
        if(fit)sx=sy=scale;
        double ox=(width-source.Width*sx)/2,oy=(height-source.Height*sy)/2;
        int Edge(double x,int limit)=>Math.Clamp((int)Math.Round(x,MidpointRounding.AwayFromZero),0,limit);
        Element Transform(Element e){
            int x=Math.Min(width-1,Edge(ox+e.X*sx,width)),y=Math.Min(height-1,Edge(oy+e.Y*sy,height));
            int right=Math.Max(x+1,Edge(ox+(e.X+e.Width)*sx,width)),bottom=Math.Max(y+1,Edge(oy+(e.Y+e.Height)*sy,height));
            int w=right-x,h=bottom-y;
            // Keep circular indicators and raster aspect ratios. Position within the adapted cell.
            if(!fit&&e.Type is "arc" or "image"){
                double f=Math.Min(w/(double)e.Width,h/(double)e.Height);
                int nw=Math.Clamp((int)Math.Round(e.Width*f),1,w),nh=Math.Clamp((int)Math.Round(e.Height*f),1,h);
                x+=(w-nw)/2;y+=(h-nh)/2;w=nw;h=nh;
            }
            float gap=(float)(e.Gap*(e.Direction is "up" or "down" or "centerVertical"?sy:sx));
            if(e.Segments>1)gap=Math.Min(gap,((e.Direction is "up" or "down" or "centerVertical"?h:w)-0.01f)/(e.Segments-1));
            return e with{X=x,Y=y,Width=w,Height=h,FontSize=(float)(e.FontSize*scale),Gap=Math.Max(0,gap),
                Radius=(float)(e.Radius*scale),StrokeWidth=(float)(e.StrokeWidth*scale),OutlineWidth=(float)(e.OutlineWidth*scale),
                GlowRadius=(float)(e.GlowRadius*scale),LineWidth=(float)(e.LineWidth*scale)};
        }
        var result=source with{Width=width,Height=height,Elements=source.Elements.Select(Transform).ToArray()};
        result.Validate();return result;
    }
}
