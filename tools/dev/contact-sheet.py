import sys; from PIL import Image
out,cols,crop=sys.argv[1],int(sys.argv[2]),[float(x) for x in sys.argv[3].split(',')]; fs=sys.argv[4:]
ims=[]
for f in fs:
    i=Image.open(f).convert('RGB'); w,h=i.size; i=i.crop((int(crop[0]*w),int(crop[1]*h),int(crop[2]*w),int(crop[3]*h))); W=1920//cols; ims.append(i.resize((W,int(i.height*W/i.width))))
h=ims[0].height; s=Image.new('RGB',(1920,h*((len(ims)+cols-1)//cols)))
for k,i in enumerate(ims): s.paste(i,((k%cols)*(1920//cols),(k//cols)*h))
s.save(out)
