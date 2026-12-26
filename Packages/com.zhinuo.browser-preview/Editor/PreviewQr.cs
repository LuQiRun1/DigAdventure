using System.Collections.Generic;
using System.Text;
using UnityEngine;

// Fixed Version 2-L byte-mode QR code for a short IPv4 preview URL.
namespace ZhiNuo.BrowserPreview { internal static class PreviewQr
{
    const int Size=25;
    public static Texture2D Create(string url)
    {
        var bytes=Encoding.ASCII.GetBytes(url);
        if(bytes.Length>32)return null;
        var bits=new List<int>();
        Add(bits,4,4);
        Add(bits,bytes.Length,8);
        foreach(var value in bytes)Add(bits,value,8);
        Add(bits,0,Mathf.Min(4,272-bits.Count));
        while(bits.Count%8!=0)bits.Add(0);
        var code=new List<int>();
        for(int i=0;i<bits.Count;i+=8)
        {
            int n=0;
            for(int j=0;j<8;j++)n=(n<<1)|bits[i+j];
            code.Add(n);
        }
        for(int pad=0;code.Count<34;pad++)code.Add(pad%2==0?236:17);
        int[] divisor=new int[10];
        divisor[9]=1;
        int root=1;
        for(int j=0;j<10;j++)
        {
            for(int i=0;i<10;i++)
            {
                divisor[i]=Multiply(divisor[i],root);
                if(i+1<10)divisor[i]^=divisor[i+1];
            }
            root=Multiply(root,2);
        }
        int[] ecc=new int[10];
        foreach(int v in code)
        {
            int factor=v^ecc[0];
            for(int i=0;i<10;i++)ecc[i]=(i<9?ecc[i+1]:0)^Multiply(divisor[i],factor);
        }
        code.AddRange(ecc);
        var modules=new bool[Size,Size];
        var reserved=new bool[Size,Size];
        void Set(int x,int y,bool black)
        {
            if(x<0 || y<0 || x>=Size || y>=Size)return;
            modules[x,y]=black;reserved[x,y]=true;
        }
        void Finder(int cx,int cy,int radius)
        {
            for(int dy=-radius;dy<=radius;dy++)
                for(int dx=-radius;dx<=radius;dx++)
                {
                    int d=Mathf.Max(Mathf.Abs(dx),Mathf.Abs(dy));
                    Set(cx+dx,cy+dy,radius==4?d!=2 && d!=4:d!=1);
                }
        }
        Finder(3,3,4);Finder(Size-4,3,4);Finder(3,Size-4,4);
        for(int i=8;i<Size-8;i++){Set(6,i,i%2==0);Set(i,6,i%2==0);}
        Finder(18,18,2);
        const int format=0x77C4; // L, mask 0, including format BCH.
        bool F(int i)=>(format>>i&1)!=0;
        for(int i=0;i<=5;i++)Set(8,i,F(i));
        Set(8,7,F(6));Set(8,8,F(7));Set(7,8,F(8));
        for(int i=9;i<15;i++)Set(14-i,8,F(i));
        for(int i=0;i<8;i++)Set(Size-1-i,8,F(i));
        for(int i=8;i<15;i++)Set(8,Size-15+i,F(i));
        Set(8,Size-8,true);
        int bit=0;
        for(int x=Size-1;x>=1;x-=2)
        {
            if(x==6)x=5;
            bool up=((x+1)&2)==0;
            for(int i=0;i<Size;i++)
                for(int j=0;j<2;j++)
                {
                    int xx=x-j,yy=up?Size-1-i:i;
                    if(reserved[xx,yy])continue;
                    bool value=bit<code.Count*8 && (code[bit/8]>>(7-bit%8)&1)!=0;
                    modules[xx,yy]=value^((xx+yy)%2==0);
                    bit++;
                }
        }
        var texture=new Texture2D(Size+8,Size+8,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,hideFlags=HideFlags.HideAndDontSave};
        for(int y=0;y<Size+8;y++)
            for(int x=0;x<Size+8;x++)
                texture.SetPixel(x,Size+7-y,x>=4 && x<Size+4 && y>=4 && y<Size+4 && modules[x-4,y-4]?Color.black:Color.white);
        texture.Apply();
        return texture;
    }

    static void Add(List<int> bits,int value,int count)
    {
        for(int i=count-1;i>=0;i--)bits.Add(value>>i&1);
    }

    static int Multiply(int x,int y)
    {
        int z=0;
        for(int i=7;i>=0;i--)
        {
            z=(z<<1)^((z>>7)*0x11D);
            z^=(y>>i&1)*x;
        }
        return z;
    }
}

}
