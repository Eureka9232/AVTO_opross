package app.avto.poll;

import android.app.*;
import android.content.*;
import android.os.Build;

public final class Alarm extends BroadcastReceiver {
    static SharedPreferences prefs(Context c){return c.getSharedPreferences("private",0);}
    static Plan plan(SharedPreferences p){
        return new Plan(p.getInt("start",540),p.getInt("end",600),p.getInt("step",10),
                p.getInt("low",0),p.getInt("high",10));
    }
    static boolean permitted(Context c){
        return Build.VERSION.SDK_INT<31 || c.getSystemService(AlarmManager.class).canScheduleExactAlarms();
    }
    static PendingIntent token(Context c){
        return PendingIntent.getBroadcast(c,1,new Intent(c,Alarm.class).setAction("app.avto.poll.CHECK"),
                PendingIntent.FLAG_IMMUTABLE|PendingIntent.FLAG_UPDATE_CURRENT);
    }
    static synchronized void schedule(Context c,long time){
        SharedPreferences p=prefs(c);
        if(!p.getBoolean("on",false))return;
        if(!permitted(c)){stop(c);return;}
        c.getSystemService(AlarmManager.class).setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP,time,token(c));
        p.edit().putLong("next",time).commit();
    }
    static synchronized void arm(Context c){
        SharedPreferences p=prefs(c); long now=System.currentTimeMillis();
        Plan plan=plan(p);
        boolean done=Plan.day(now).equals(p.getString("attempt",""));
        boolean pending=p.getLong("limit",0)>now;
        schedule(c,pending?Math.max(now+1500,p.getLong("due",0)):plan.open(now)&&!done?now+1500:plan.next(now,done));
    }
    static synchronized void stop(Context c){
        prefs(c).edit().putBoolean("on",false).remove("next").remove("due").remove("limit").remove("message").commit();
        c.getSystemService(AlarmManager.class).cancel(token(c));
        c.stopService(new Intent(c,Worker.class));
    }
    static synchronized void log(Context c,String text){
        SharedPreferences p=prefs(c);
        String s=Plan.CLOCK.format(Plan.at(System.currentTimeMillis()))+"   "+text+"\n"+p.getString("journal","");
        p.edit().putString("journal",s.substring(0,Math.min(s.length(),12000))).apply();
    }
    @Override public void onReceive(Context c,Intent intent) {
        SharedPreferences p=prefs(c);
        if(!p.getBoolean("on",false))return;
        if(!"app.avto.poll.CHECK".equals(intent.getAction())){arm(c);return;}
        long now=System.currentTimeMillis();
        schedule(c,plan(p).next(now,false));
        try { c.startForegroundService(new Intent(c,Worker.class)); }
        catch(RuntimeException e){log(c,"Android не разрешил фоновую проверку");}
    }
}
