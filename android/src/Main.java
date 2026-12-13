package app.avto.poll;

import android.app.*;
import android.content.*;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.provider.Settings;
import android.text.InputType;
import android.view.*;
import android.widget.*;
import android.graphics.*;
import android.graphics.drawable.GradientDrawable;
import org.drinkless.tdlib.TdApi.*;
import java.util.Locale;

public final class Main extends Activity {
    private static final int BLUE=0xff176cda, INK=0xff122841, MUTED=0xff506782, BG=0xfff5f8fe;
    private SharedPreferences p;
    private LinearLayout body;
    private int dp(int n){return Math.round(getResources().getDisplayMetrics().density*n);}
    private GradientDrawable shape(int color,int r){
        GradientDrawable d=new GradientDrawable();d.setColor(color);d.setCornerRadius(dp(r));return d;
    }
    private LinearLayout column(){
        LinearLayout l=new LinearLayout(this);l.setOrientation(LinearLayout.VERTICAL);l.setPadding(dp(24),dp(16),dp(24),dp(20));return l;
    }
    private TextView label(LinearLayout l,String text,int size,int color){
        TextView t=new TextView(this);t.setText(text);t.setTextSize(size);t.setTextColor(color);
        t.setPadding(0,dp(6),0,dp(6));t.setGravity(Gravity.CENTER_HORIZONTAL);
        if(size>=20)t.setTypeface(Typeface.create("sans-serif-medium",0));
        l.addView(t,-1,-2);return t;
    }
    private Button action(LinearLayout l,String title,boolean primary,Runnable task){
        Button b=new Button(this);b.setText(title);b.setAllCaps(false);b.setTextSize(16);b.setTextColor(primary?Color.WHITE:BLUE);
        b.setBackground(shape(primary?BLUE:0xffe6effc,15));b.setElevation(0);
        LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(-1,dp(50));lp.topMargin=dp(10);l.addView(b,lp);
        b.setOnClickListener(v->task.run());return b;
    }
    private EditText field(LinearLayout l,String title,String value,int type){
        TextView t=label(l,title,14,MUTED);t.setGravity(Gravity.START);
        EditText e=new EditText(this);e.setSingleLine(true);e.setInputType(type);e.setText(value);e.setTextSize(17);
        e.setTextColor(INK);e.setPadding(dp(12),0,dp(12),0);e.setBackground(shape(Color.WHITE,10));
        e.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO);l.addView(e,-1,dp(48));return e;
    }
    private static String val(EditText t){return t.getText().toString().trim();}
    private void toast(String text){Toast.makeText(this,text,Toast.LENGTH_LONG).show();}
    private void dialog(String title,String message){
        new AlertDialog.Builder(this).setTitle(title).setMessage(message).setPositiveButton("Закрыть",null).show();
    }
    @Override public void onCreate(Bundle b){
        super.onCreate(b);
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_SECURE);
        getWindow().setStatusBarColor(BG);
        getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR);
        p=Alarm.prefs(this);
        ScrollView root=new ScrollView(this);root.setBackgroundColor(BG);root.setFillViewport(true);
        root.setOnApplyWindowInsetsListener((v,i)->{
            v.setPadding(i.getSystemWindowInsetLeft(),i.getSystemWindowInsetTop(),i.getSystemWindowInsetRight(),i.getSystemWindowInsetBottom());return i;});
        body=column();root.addView(body);setContentView(root);
        Telegram.io.execute(()->{try{Telegram.connect(this);}catch(Throwable e){Telegram.error="Не удалось открыть сессию. Проверьте устройство.";Telegram.update();}});
    }
    @Override public void onResume(){
        super.onResume();Telegram.changed=()->runOnUiThread(this::draw);
        if(p.getBoolean("on",false)&&!Alarm.permitted(this))Alarm.stop(this);
        draw();
    }
    @Override public void onPause(){Telegram.changed=null;super.onPause();}
    private void draw(){
        if(isFinishing()||isDestroyed())return;
        body.removeAllViews();
        label(body,"ПРАКТИКА   /   ANDROID",13,BLUE);
        if(!Telegram.ready()){signIn();return;}
        boolean on=p.getBoolean("on",false);
        Plan plan=Alarm.plan(p);
        label(body,p.getString("group","Выберите группу"),24,INK);
        label(body,on?"●  Расписание включено":"○  Расписание выключено",15,on?0xff127454:MUTED);
        Button power=action(body,on?"■":"▶",true,this::toggle);
        power.setContentDescription(on?"Остановить скрипт":"Запустить скрипт");
        power.setTextSize(42);power.setBackground(shape(BLUE,90));
        LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(dp(154),dp(154));lp.gravity=Gravity.CENTER;lp.topMargin=dp(15);lp.bottomMargin=dp(8);power.setLayoutParams(lp);
        TextView caption=label(body,on?"Остановить скрипт":"Запустить скрипт",22,INK);
        caption.setOnClickListener(v->toggle());
        long due=p.getLong("due",0);
        label(body,on?(due>0?"Ответ ":"Проверка ")+Plan.CLOCK.format(Plan.at(due>0?due:p.getLong("next",0)))+" МСК":"Голосование от вашего аккаунта",14,MUTED);
        label(body,"Пн – Пт     "+Plan.time(plan.start)+" – "+Plan.time(plan.end)+" МСК\nКаждые "+plan.step+" мин   ·   Задержка "+plan.low+"–"+plan.high+" мин",16,INK);
        label(body,"«Приступил к практике ДД.ММ» → «Приступил»",14,MUTED);
        action(body,"Группа и расписание",false,this::settings);
        action(body,"Журнал проверок",false,()->dialog("Журнал · МСК",p.getString("journal","Проверок пока нет")));
        action(body,"Выйти из Telegram",false,()->new AlertDialog.Builder(this).setTitle("Отключить этот сеанс?")
            .setMessage("Расписание остановится. Другие устройства останутся подключёнными.")
            .setNegativeButton("Отмена",null).setPositiveButton("Выйти",(d,w)->{
                Alarm.stop(this);p.edit().remove("group").remove("author").remove("authorId").remove("groupId").apply();
                Telegram.send(new LogOut());}).show());
    }
    private void signIn(){
        label(body,"Подключение Telegram",25,INK);
        label(body,"Приложение использует Telegram API. Сеанс хранится на этом телефоне.",15,MUTED);
        if(!Telegram.error.isEmpty())label(body,Telegram.error,15,0xffac3138);
        if(!p.contains("api")){
            label(body,"Получите свои ключи в разделе API development tools. Никому не передавайте ключи и код входа.",15,INK);
            action(body,"Открыть my.telegram.org",false,()->startActivity(new Intent(Intent.ACTION_VIEW,Uri.parse("https://my.telegram.org/apps"))));
            EditText id=field(body,"API ID","",2);
            EditText hash=field(body,"API hash","",129);
            action(body,"Подключить",true,()->{
                String a=val(id),b=val(hash);
                Telegram.io.execute(()->{try{Telegram.configure(this,a,b);}catch(Throwable e){runOnUiThread(()->toast("Проверьте API ID, API hash и совместимость телефона"));}});
            });return;
        }
        AuthorizationState a=Telegram.auth;
        String hint=a instanceof AuthorizationStateWaitPhoneNumber?"Номер телефона с кодом страны":
            a instanceof AuthorizationStateWaitCode?"Код входа из Telegram":
            a instanceof AuthorizationStateWaitPassword?"Пароль двухэтапной проверки":
            a instanceof AuthorizationStateWaitEmailAddress?"Электронная почта":
            a instanceof AuthorizationStateWaitEmailCode?"Код из письма":null;
        if(hint!=null){
            EditText value=field(body,hint,"",a instanceof AuthorizationStateWaitPhoneNumber?3:
                    a instanceof AuthorizationStateWaitEmailAddress?33:129);
            action(body,"Продолжить",true,()->{
                String s=value.getText().toString();value.setText("");Telegram.login(s);
            });
        }else label(body,(a==null||a instanceof AuthorizationStateWaitTdlibParameters)?"Подключение…":"Для этого аккаунта требуется дополнительный способ входа, который приложение не поддерживает.",16,MUTED);
        if(Telegram.client!=null)action(body,"Сбросить подключение",false,()->Telegram.send(new LogOut()));
    }
    private void toggle(){
        if(p.getBoolean("on",false)){Alarm.stop(this);Alarm.log(this,"Остановлено");draw();return;}
        if(!p.contains("groupId")){settings();return;}
        if(Build.VERSION.SDK_INT>=33 && checkSelfPermission("android.permission.POST_NOTIFICATIONS")!=0)
            requestPermissions(new String[]{"android.permission.POST_NOTIFICATIONS"},4);
        if(!Alarm.permitted(this)){
            toast("Разрешите точные будильники и нажмите запуск ещё раз");
            startActivity(new Intent(Settings.ACTION_REQUEST_SCHEDULE_EXACT_ALARM,Uri.parse("package:"+getPackageName())));return;
        }
        new AlertDialog.Builder(this).setTitle("Включить автоответ?")
            .setMessage(p.getString("group","")+"\nАвтор: "+p.getString("author","")+"\n\nПо будням приложение будет от вашего имени выбирать «Приступил» в сегодняшнем опросе без дополнительных подтверждений. Отключите другие устройства.")
            .setNegativeButton("Отмена",null).setPositiveButton("Включить",(d,w)->{
                p.edit().putBoolean("on",true).commit();Alarm.arm(this);Alarm.log(this,"Включено");draw();
            }).show();
    }
    private void settings(){
        if(p.getBoolean("on",false)){toast("Сначала остановите скрипт");return;}
        Plan old=Alarm.plan(p);LinearLayout l=column();ScrollView sv=new ScrollView(this);sv.addView(l);
        EditText group=field(l,"Точное название группы",p.getString("group",""),1);
        EditText from=field(l,"Начало · МСК",Plan.time(old.start),1);
        EditText to=field(l,"Конец · МСК",Plan.time(old.end),1);
        EditText step=field(l,"Интервал проверок, мин",String.valueOf(old.step),2);
        EditText low=field(l,"Минимальная задержка, мин",String.valueOf(old.low),2);
        EditText high=field(l,"Максимальная задержка, мин",String.valueOf(old.high),2);
        AlertDialog dlg=new AlertDialog.Builder(this).setTitle("Группа и расписание").setView(sv)
            .setPositiveButton("Найти опрос",null).setNegativeButton("Отмена",null).show();
        Button save=dlg.getButton(-1);
        save.setOnClickListener(v->{
            final String title=val(group);
            if(title.isEmpty()){toast("Укажите группу");return;}
            final Plan plan;
            try{plan=new Plan(Plan.minute(val(from)),Plan.minute(val(to)),Integer.parseInt(val(step)),Integer.parseInt(val(low)),Integer.parseInt(val(high)));}
            catch(IllegalArgumentException ex){toast("Введите время ЧЧ:ММ, шаг 1–120 мин и диапазон 0–60 мин в пределах дня");return;}
            save.setEnabled(false);save.setText("Поиск…");
            Telegram.io.execute(()->{
                try{
                    long id=Telegram.findGroup(title);
                    Message sample=Telegram.latest(id);
                    long author=Telegram.sender(sample);
                    String name=Telegram.senderName(author);
                    runOnUiThread(()->{
                        if(!dlg.isShowing())return;
                        dlg.dismiss();
                        new AlertDialog.Builder(this).setTitle("Проверьте образец")
                            .setMessage(title+"\n"+name+"\n"+Telegram.poll(sample).question.text+"\n\nИскать опросы этого автора с датой текущего дня?")
                            .setPositiveButton("Сохранить",(d,w)->{
                                p.edit().putLong("groupId",id).putLong("authorId",author).putString("group",title).putString("author",name)
                                .putInt("start",plan.start).putInt("end",plan.end).putInt("step",plan.step).putInt("low",plan.low).putInt("high",plan.high).commit();
                                draw();toast("Сохранено. Нажмите «Запустить скрипт».");
                            }).setNegativeButton("Отмена",null).show();
                    });
                }catch(Exception e){runOnUiThread(()->{save.setEnabled(true);save.setText("Найти опрос");toast(e.getClass()==Exception.class?e.getMessage():"Не удалось проверить группу");});}
            });
        });
    }
}

