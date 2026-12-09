
# **ZapCapture Product Requirements Document (PRD)**

## **1. Executive Summary**
**ZapCapture** is a screen recording application built in **C#, WPF, .NET 9** for Windows, designed for ease of use and viral adoption. It offers two recording modes: **Zap Mode** (quick, short recordings) and **Long Mode** (extended recordings), with a **freemium model**:
- **Free Users**: 3-minute recording limit, microphone audio, local saving, local clip sharing with a “Made with ZapCapture” watermark and referral link.
- **Premium Users**: Unlimited duration, system audio, editing, cloud storage/sharing via Supabase ($5/month subscription or $20 lifetime purchase).
- **No Trial Period**: Users purchase to access premium features, relying on the free version’s utility to drive conversions.
- **Viral Feature**: Share clips on social media (WhatsApp, Twitter, Instagram, etc.) to boost adoption, with referral links and a “Share to Unlock” incentive (one 5-minute recording for free users after sharing).
- **Licensing System**: Supabase-based for premium users only, with auto-generated keys (`ZAP-XXXX-XXXX-XXXX`), device limits (2 for subscriptions, 3 for lifetime), and automatic deactivation on subscription end.
- **Admin Portal**: WPF-based, manages premium users, subscriptions, purchases, keys, devices, and detects leaked keys.
- **Cost Optimization**: No Supabase for free users, minimal backend usage to stay in free tier (~5,000 users, ~$7/month for 1,000 users, ~$107/month for 10,000).
- **No Additional Hosting**: Supabase provides all backend infrastructure (database, authentication, APIs, Edge Functions, storage).

**Objective**: Deliver a user-friendly, cost-effective screen recording app with a robust licensing system and viral sharing to maximize adoption while minimizing operational costs.

---

## **2. Features**

### **2.1 Recording Modes**
- **Zap Mode**:
  - Start: Long left mouse click (2 seconds) or Ctrl + long click for area selection.
  - Stop: Release mouse or press Esc.
  - Use Case: Quick, short recordings (e.g., demos, highlights).
- **Long Mode**:
  - Start: Same as Zap Mode.
  - Stop: Press Esc.
  - Use Case: Extended recordings (e.g., tutorials, gameplay).
- **Free User Limits**:
  - 3-minute maximum duration (enforced client-side with tamper-resistant `Stopwatch`).
  - Microphone audio only.
  - Local saving (e.g., `C:\Videos\ZapCapture_20250717_201000.mp4`).
  - Local clip sharing with watermark.
- **Premium User Features**:
  - Unlimited duration.
  - System audio recording.
  - Editing (trim, annotate) using FFmpeg.
  - Cloud storage/sharing via Supabase Storage.

### **2.2 Hotkeys**
- Configurable hotkeys for starting/stopping recordings, stored in:
  - Free users: Local `settings.json` (encrypted with `ProtectedData`).
  - Premium users: Supabase `user_settings` table, synced with local `settings.json`.

### **2.3 Clip-Sharing Feature (Viral)**
- **Purpose**: Drive adoption by allowing users to share clips on social media (WhatsApp, Twitter, Instagram, Facebook, etc.) with a referral link.
- **Implementation**:
  - **Post-Recording**: “Share Clip” button in save dialog (e.g., “Saved to C:\Videos\ZapCapture_20250717_201000.mp4”).
  - **Clip Processing**:
    - Free users: Trim to 30 seconds, add “Made with ZapCapture” watermark using FFmpeg.
    - Premium users: Unlimited duration, no watermark.
    - Example C#:
      ```csharp
      public async Task<string> TrimAndWatermarkClip(string inputPath, bool isPremium, int maxDuration = 30)
      {
        var outputPath = Path.Combine(Path.GetDirectoryName(inputPath), $"clip_{Path.GetFileName(inputPath)}");
        var watermark = isPremium ? "" : "-vf \"drawtext=text='Made with ZapCapture':fontcolor=white:fontsize=24\"";
        var duration = isPremium ? "" : $"-t {maxDuration}";
        var process = new Process
        {
          StartInfo = new ProcessStartInfo
          {
            FileName = "ffmpeg",
            Arguments = $"-i \"{inputPath}\" {duration} {watermark} -c:v copy -c:a copy \"{outputPath}\"",
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true
          }
        };
        process.Start();
        await process.WaitForExitAsync();
        return outputPath;
      }
      ```
  - **Sharing**:
    - Free users: Share locally via Windows `DataTransferManager` with referral link (`https://zapcapture.com/ref=generated_id`).
    - Premium users: Upload to Supabase Storage (`clips/{user_id}`), generate 7-day expiry URL.
    - Example C#:
      ```csharp
      public async Task ShareClipAsync(string filePath, bool isPremium)
      {
        var clipPath = await TrimAndWatermarkClip(filePath, isPremium);
        var url = isPremium ? await UploadClipAsync(clipPath, Cache.UserId) : clipPath;
        var referralId = Cache.ReferralId ?? Guid.NewGuid().ToString();
        DataTransferManager.GetForCurrentView().DataRequested += (sender, args) =>
        {
          args.Request.Data.Properties.Title = "My ZapCapture Clip";
          args.Request.Data.SetText($"Check out my clip! {url} Get ZapCapture: https://zapcapture.com/ref={referralId}");
          args.Request.Data.SetStorageItems(new[] { StorageFile.GetFileFromPathAsync(clipPath).GetAwaiter().GetResult() });
        };
        DataTransferManager.ShowShareUI();
      }

      public async Task<string> UploadClipAsync(string filePath, string userId)
      {
        var client = new HttpClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", SupabaseApiKey);
        var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(File.ReadAllBytes(filePath)), "file", Path.GetFileName(filePath));
        var response = await client.PostAsync($"https://your-supabase-url/storage/v1/object/clips/{userId}/{Path.GetFileName(filePath)}", content);
        var url = $"https://your-supabase-url/storage/v1/object/public/clips/{userId}/{Path.GetFileName(filePath)}?expires_in=604800";
        return url;
      }
      ```
  - **Referral Tracking**:
    - Free users: Generate `referral_id` locally (store in `settings.json`), sync to `users.referral_code` on premium signup.
    - Premium users: Store `referral_code` in `users` table.
    - Edge Function (`track_referral`) logs referrals, applies 10% discount to first subscription.
    - Example:
      ```typescript
      import { serve } from 'https://deno.land/std/http/server.ts';
      import { supabase } from './supabase.ts';

      serve(async (req) => {
        const { referral_code, new_user_id } = await req.json();
        const { data } = await supabase.from('users').select('id').eq('referral_code', referral_code).single();
        if (data) {
          await supabase.from('referrals').insert({ referrer_id: data.id, new_user_id });
        }
        return new Response('Referral tracked', { status: 200 });
      });
      ```
  - **“Share to Unlock”**:
    - Free users get one 5-minute recording after sharing a clip (tracked in `settings.json`).
    - Example:
      ```csharp
      public void UnlockExtendedRecording()
      {
        if (Settings.HasSharedClip) return;
        Settings.HasSharedClip = true;
        File.WriteAllText("settings.json", JsonSerializer.Serialize(Settings, new JsonSerializerOptions { WriteIndented = true }));
      }
      ```

### **2.4 Licensing System**
- **Free Users**:
  - No Supabase interaction (no authentication, no license validation).
  - 3-minute limit enforced client-side with obfuscated `Stopwatch` (e.g., Dotfuscator).
  - Local saving/sharing, settings in `settings.json` (encrypted).
  - Example:
    ```csharp
    public void StartRecording()
    {
      if (Cache.Role != "premium")
      {
        var stopwatch = Stopwatch.StartNew();
        Task.Run(async () =>
        {
          await Task.Delay(TimeSpan.FromMinutes(3));
          if (stopwatch.IsRunning) StopRecording();
        });
      }
      // Start recording
    }
    ```
- **Premium Users**:
  - Supabase authentication (email, Google, GitHub).
  - Auto-generated keys (`ZAP-XXXX-XXXX-XXXX`) via Edge Functions.
  - Device limits: 2 (subscriptions), 3 (lifetime) to prevent key leakage.
  - Validation on startup, cached for 24 hours in `settings.json`.
  - Example:
    ```csharp
    public async Task<bool> IsPremiumAsync()
    {
      if (IsCacheValid()) return Cache.Role == "premium";
      var client = new HttpClient();
      client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Jwt);
      var deviceId = GetDeviceId();
      var response = await client.PostAsync(
        "https://your-supabase-url/functions/v1/register_device",
        new StringContent(JsonSerializer.Serialize(new { user_id = Cache.UserId, license_key = Cache.LicenseKey, device_id = deviceId }), Encoding.UTF8, "application/json")
      );
      if (response.StatusCode == HttpStatusCode.Forbidden) return false;
      response = await client.PostAsync(
        "https://your-supabase-url/functions/v1/validate_key",
        new StringContent(JsonSerializer.Serialize(new { key = Cache.LicenseKey, user_id = Cache.UserId }), Encoding.UTF8, "application/json")
      );
      var result = JsonSerializer.Deserialize<Dictionary<string, string>>(await response.Content.ReadAsStringAsync());
      UpdateCache(result["role"], DateTime.UtcNow.AddHours(24));
      return result["is_valid"] && result["role"] == "premium";
    }

    public string GetDeviceId()
    {
      var input = $"{System.Guid.NewGuid()}{Environment.MachineName}";
      using var sha256 = SHA256.Create();
      var bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(input));
      return Convert.ToBase64String(bytes).Substring(0, 32);
    }
    ```
- **No Trial Period**: Users purchase to access premium features, relying on free mode’s utility (Zap Mode, clip sharing) to drive conversions.

---

## **3. Customer Purchase Process Flow**
1. **Initiate Purchase**:
   - “Upgrade” button in settings or on 3-minute limit prompt.
   - Options: Monthly Subscription ($5/month) or Lifetime License ($20).
2. **Create Supabase Account**:
   - Prompt free users to sign up (email, Google, GitHub).
   - Store `user_id`, `email`, `role=free`, `referral_code` in `users` table.
   - Example:
     ```csharp
     public async Task<string> SignUpAsync(string email, string password)
     {
       var client = new HttpClient();
       var response = await client.PostAsync(
         "https://your-supabase-url/auth/v1/signup",
         new StringContent(JsonSerializer.Serialize(new { email, password, data: { referral_code = Guid.NewGuid().ToString() } }), Encoding.UTF8, "application/json")
       );
       var json = await response.Content.ReadAsStringAsync();
       var result = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
       return result["access_token"];
     }
     ```
3. **Stripe Checkout**:
   - Call `create_checkout_session` Edge Function, open Stripe URL in browser.
   - Example Edge Function:
     ```typescript
     import { serve } from 'https://deno.land/std/http/server.ts';
     import { Stripe } from 'https://deno.land/x/stripe/mod.ts';

     const stripe = new Stripe('your-stripe-secret-key');
     serve(async (req) => {
       const { user_id, plan } = await req.json();
       const session = await stripe.checkout.sessions.create({
         payment_method_types: ['card'],
         line_items: [{ price: plan === 'subscription' ? 'price_sub_id' : 'price_lifetime_id', quantity: 1 }],
         mode: plan === 'subscription' ? 'subscription' : 'payment',
         success_url: 'https://zapcapture.com/success',
         cancel_url: 'https://zapcapture.com/cancel',
         metadata: { user_id }
       });
       return new Response(JSON.stringify({ url: session.url }), { status: 200 });
     });
     ```
4. **Payment Processing and Key Generation**:
   - Stripe webhook (`customer.subscription.created` or `payment_intent.succeeded`) triggers `handle_payment` Edge Function.
   - Insert into `subscriptions` or `purchases`, generate key, set `users.role=premium`, email key via SendGrid.
   - Example:
     ```typescript
     import { serve } from 'https://deno.land/std/http/server.ts';
     import { supabase } from './supabase.ts';

     serve(async (req) => {
       const { type, data } = await req.json();
       if (type === 'payment_intent.succeeded' || type === 'customer.subscription.created') {
         const { user_id, plan } = data.object.metadata;
         const key = `ZAP-${crypto.randomUUID().replace('-', '').substring(0, 12).match(/.{4}/g).join('-').toUpperCase()}`;
         await supabase.from('license_keys').insert({ user_id, key, type: plan, status: 'active' });
         await supabase.from('users').update({ role: 'premium' }).eq('id', user_id);
         if (type === 'customer.subscription.created') {
           await supabase.from('subscriptions').insert({ user_id, stripe_subscription_id: data.object.id, status: 'active', start_date: new Date() });
         } else {
           await supabase.from('purchases').insert({ user_id, stripe_payment_id: data.object.id, product: 'lifetime_premium', status: 'active' });
         }
         // Send email with key
       }
       return new Response('OK', { status: 200 });
     });
     ```
5. **Device Registration**:
   - Validate device limit (2–3) via `register_device` Edge Function.
   - Example:
     ```typescript
     import { serve } from 'https://deno.land/std/http/server.ts';
     import { supabase } from './supabase.ts';

     serve(async (req) => {
       const { user_id, license_key, device_id } = await req.json();
       const { data: key } = await supabase.from('license_keys').select('id, user_id, type').eq('key', license_key).single();
       if (!key || key.user_id !== user_id) return new Response('Invalid key', { status: 401 });
       const maxDevices = key.type === 'lifetime' ? 3 : 2;
       const { data: devices } = await supabase.from('devices').select('id').eq('license_key_id', key.id);
       if (devices.length >= maxDevices) {
         await supabase.from('license_keys').update({ status: 'pending_review' }).eq('id', key.id);
         return new Response('Device limit exceeded', { status: 403 });
       }
       await supabase.from('devices').upsert({ user_id, license_key_id: key.id, device_id, status: 'active', last_seen: new Date() });
       return new Response('Device registered', { status: 200 });
     });
     ```
6. **Notify User**:
   - App receives key/role update via WebSocket, shows: “Premium activated! Key: ZAP-XXXX-XXXX-XXXX”.

---

## **4. Automatic Subscription Deactivation**
- **Purpose**: Revert premium users to free mode when their subscription ends (canceled or payment fails).
- **Process**:
  - **Trigger**: Stripe webhook (`customer.subscription.deleted` or `customer.subscription.updated` with `status=canceled`).
  - **Edge Function (`handle_subscription`)**:
    - Update `subscriptions.status=canceled`, `end_date=NOW()`.
    - Update `license_keys.status=revoked`.
    - Update `devices.status=inactive`.
    - Update `users.role=free`.
    - Log in `logs` table.
    - Example:
      ```typescript
      import { serve } from 'https://deno.land/std/http/server.ts';
      import { supabase } from './supabase.ts';

      serve(async (req) => {
        const signature = req.headers.get('stripe-signature');
        const body = await req.text();
        try {
          const event = await verifyRequest(body, signature, 'your-stripe-webhook-secret');
          const { type, data } = event;
          if (type === 'customer.subscription.deleted' || (type === 'customer.subscription.updated' && data.object.status === 'canceled')) {
            const { user_id } = data.object.metadata;
            await supabase.from('subscriptions').update({ status: 'canceled', end_date: new Date() }).eq('stripe_subscription_id', data.object.id);
            await supabase.from('license_keys').update({ status: 'revoked' }).eq('user_id', user_id);
            await supabase.from('devices').update({ status: 'inactive' }).eq('user_id', user_id);
            await supabase.from('users').update({ role: 'free' }).eq('id', user_id);
            await supabase.from('logs').insert({ admin_id: null, action: 'subscription_canceled', details: { user_id, stripe_subscription_id: data.object.id } });
          }
          return new Response('OK', { status: 200 });
        } catch (error) {
          return new Response('Invalid signature', { status: 400 });
        }
      });
      ```
  - **Real-Time Notification**:
    - App subscribes to `users` changes via WebSocket.
    - Example:
      ```csharp
      public async Task SubscribeToKeyChanges(string userId)
      {
        var client = new WebSocketClient("wss://your-supabase-url/realtime/v1");
        await client.ConnectAsync();
        await client.SubscribeAsync("users", $"id=eq.{userId}", async (data) => {
          if (data.role == "free") {
            UpdateCache("free", DateTime.UtcNow);
            Dispatcher.Invoke(() => ShowMessage("Subscription ended. Reverted to free mode."));
          }
        });
      }
      ```
  - **User Experience**: Show: “Subscription ended. Reverted to free mode.” with “Upgrade” button.
- **Cost Impact**: ~200 KB database, ~200 Edge Function calls for 200 cancellations/month (2,000 premium users), within free tier.

---

## **5. Administration Workflow**
- **Admin Portal**: WPF-based, accessible to users with `role=admin`.
- **Tabs**:
  - **Users**: View (`email`, `role`, `id`), update roles, delete (`status=inactive`).
  - **Subscriptions**: View (`user_id`, `status`, dates), cancel via Stripe.
  - **Purchases**: View (`user_id`, `product`, date), refund via Stripe.
  - **License Keys**: View (`user_id`, `key`, `type`, `status`), revoke/regenerate.
  - **Devices**: View (`user_id`, `device_id`, `last_seen`), deactivate.
  - **Flagged Keys**: View keys with `status=pending_review`, revoke/regenerate.
  - **Analytics**: Show active subscriptions, revenue, referral metrics.
- **Example XAML**:
  ```xaml
  <Window x:Class="ZapCapture.AdminPortal" xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" Title="ZapCapture Admin Portal" Width="800" Height="600">
    <Grid>
      <TabControl>
        <TabItem Header="Users">
          <StackPanel>
            <DataGrid x:Name="UsersGrid" ItemsSource="{Binding Users}" AutoGenerateColumns="True" />
            <Button Content="Make Admin" Click="MakeAdmin_Click" Margin="10" />
          </StackPanel>
        </TabItem>
        <TabItem Header="Flagged Keys">
          <StackPanel>
            <DataGrid x:Name="FlaggedKeysGrid" ItemsSource="{Binding FlaggedKeys}" AutoGenerateColumns="True" />
            <Button Content="Revoke and Regenerate" Click="RevokeAndRegenerate_Click" Margin="10" />
          </StackPanel>
        </TabItem>
      </TabControl>
    </Grid>
  </Window>
  ```
- **Example C#**:
  ```csharp
  public partial class AdminPortal : Window
  {
    private readonly HttpClient _client = new HttpClient();
    public ObservableCollection<User> Users { get; set; } = new ObservableCollection<User>();
    public ObservableCollection<LicenseKey> FlaggedKeys { get; set; } = new ObservableCollection<LicenseKey>();

    public AdminPortal(string jwt)
    {
      InitializeComponent();
      _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
      DataContext = this;
      LoadUsers();
      LoadFlaggedKeys();
    }

    private async void LoadUsers()
    {
      var response = await _client.GetAsync("https://your-supabase-url/rest/v1/users");
      var json = await response.Content.ReadAsStringAsync();
      var users = JsonSerializer.Deserialize<List<User>>(json);
      Users.Clear();
      foreach (var user in users) Users.Add(user);
    }

    private async void LoadFlaggedKeys()
    {
      var response = await _client.GetAsync("https://your-supabase-url/rest/v1/license_keys?status=eq.pending_review");
      var json = await response.Content.ReadAsStringAsync();
      var keys = JsonSerializer.Deserialize<List<LicenseKey>>(json);
      FlaggedKeys.Clear();
      foreach (var key in keys) FlaggedKeys.Add(key);
    }

    private async void RevokeAndRegenerate_Click(object sender, RoutedEventArgs e)
    {
      var selectedKey = FlaggedKeysGrid.SelectedItem as LicenseKey;
      if (selectedKey != null)
      {
        await _client.PostAsync(
          "https://your-supabase-url/functions/v1/regenerate_key",
          new StringContent(JsonSerializer.Serialize(new { user_id = selectedKey.UserId }), Encoding.UTF8, "application/json")
        );
        LoadFlaggedKeys();
      }
    }
  }
  ```

---

## **6. Backend Requirements (Supabase)**
- **Scope**: Premium users only (free users use client-side logic).
- **Database Schema**:
  - **users**: `id` (UUID), `email` (text, unique), `role` (enum: `premium`, `admin`), `status` (enum: `active`, `inactive`), `referral_code` (text, unique), `created_at` (timestamp).
  - **subscriptions**: `id` (UUID), `user_id` (UUID), `stripe_subscription_id` (text), `status` (enum: `active`, `canceled`), `start_date` (timestamp), `end_date` (timestamp).
  - **purchases**: `id` (UUID), `user_id` (UUID), `stripe_payment_id` (text), `product` (enum: `lifetime_premium`), `status` (enum: `active`, `refunded`), `purchase_date` (timestamp).
  - **license_keys**: `id` (UUID), `user_id` (UUID), `key` (text, unique), `type` (enum: `subscription`, `lifetime`), `status` (enum: `active`, `revoked`, `pending_review`), `created_at` (timestamp).
  - **devices**: `id` (UUID), `user_id` (UUID), `license_key_id` (UUID), `device_id` (text, unique), `last_seen` (timestamp), `status` (enum: `active`, `inactive`).
  - **logs**: `id` (UUID), `admin_id` (UUID), `action` (text), `details` (jsonb), `timestamp` (timestamp).
  - **referrals**: `id` (UUID), `referrer_id` (UUID), `new_user_id` (UUID), `created_at` (timestamp).
  - **RLS Policies**:
    ```sql
    CREATE POLICY premium_access ON users USING (auth.uid() = id OR current_user_role() = 'admin');
    CREATE POLICY device_access ON devices USING (auth.uid() = user_id OR current_user_role() = 'admin');
    CREATE POLICY admin_logs ON logs USING (current_user_role() = 'admin');
    ```
- **Edge Functions** (TypeScript, Deno):
  - `create_checkout_session`: Generate Stripe Checkout URL.
  - `handle_payment`: Process Stripe webhooks, generate key.
  - `validate_key`: Verify key and `user_id`.
  - `register_device`: Check device limit, register device.
  - `track_referral`: Log referrals, apply discounts.
  - `regenerate_key`: Revoke old key, generate new, email user.
  - Example (`regenerate_key`):
    ```typescript
    import { serve } from 'https://deno.land/std/http/server.ts';
    import { supabase } from './supabase.ts';

    serve(async (req) => {
      const { user_id } = await req.json();
      await supabase.from('license_keys').update({ status: 'revoked' }).eq('user_id', user_id);
      const newKey = `ZAP-${crypto.randomUUID().replace('-', '').substring(0, 12).match(/.{4}/g).join('-').toUpperCase()}`;
      await supabase.from('license_keys').insert({ user_id, key: newKey, type: 'lifetime', status: 'active' });
      // Send email with newKey
      return new Response('Key regenerated', { status: 200 });
    });
    ```
- **APIs** (REST):
  - `GET /users`, `GET /subscriptions`, `GET /purchases`, `GET /license_keys`, `GET /devices`, `GET /referrals`: Admins fetch all; premium users fetch own.
  - `PATCH /users`, `PATCH /license_keys`, `PATCH /devices`: Admin updates.
  - `POST /logs`: Log admin actions.
- **Storage**: Premium clips in `clips/{user_id}`, 50 MB/clip, 7-day expiry.
- **Cron Job**: Delete expired clips (`pg_cron`).

---

## **7. Security and Key Leakage Prevention**
- **Free Users**:
  - Client-side 3-minute limit using obfuscated code (Dotfuscator).
  - Settings in encrypted `settings.json`.
- **Premium Users**:
  - Keys bound to `user_id` (validated via `validate_key`).
  - Device limits (2–3) via `devices` table.
  - Flagged keys (`status=pending_review`) for excessive devices.
  - Revoke/regenerate keys via admin portal.
- **RLS**: Restrict table access to `auth.uid()=user_id` or `role=admin`.
- **Webhook Security**: Verify Stripe signatures in Edge Functions.

---

## **8. Cost Estimates**
- **Small (1,000 users, 800 free, 200 premium, 20 cancellations/month)**:
  - Supabase: $0 (free tier, ~0.4 MB database, ~12,020 Edge Function calls, ~2 GB storage).
  - Stripe: ~$7/month (20 subscriptions, 10 lifetime; 2.9% + $0.30 fees).
  - SendGrid: $0 (free tier, ~210 emails).
  - **Total**: ~$7/month.
- **Medium (10,000 users, 8,000 free, 2,000 premium, 200 cancellations/month)**:
  - Supabase: $37/month (Pro $25 + $12 for 92 GB storage).
  - Stripe: ~$70/month (200 subscriptions, 100 lifetime).
  - SendGrid: $0 (free tier, ~2,100 emails).
  - **Total**: ~$107/month.
- **Large (50,000 users, 40,000 free, 10,000 premium, 1,000 cancellations/month)**:
  - Supabase: $149.50/month (Pro $25 + $124.50 for 996 GB storage).
  - Stripe: ~$350/month (1,000 subscriptions, 500 lifetime).
  - SendGrid: $15/month (40,000 emails).
  - **Total**: ~$514.50/month.
- **Optimization**:
  - No Supabase for free users saves ~8 MB storage, ~240,000 API calls/month for 10,000 users.
  - Cap premium clips at 50 MB, delete after 7 days.
  - Offer annual subscriptions ($50/year) to reduce Stripe fees.

---

## **9. Implementation Notes**
- **No Additional Hosting**: Supabase provides database, authentication, APIs, Edge Functions, and storage.
- **Development**:
  - Use Supabase CLI to deploy Edge Functions (`supabase functions deploy`).
  - Test Stripe webhooks with Stripe CLI (`stripe trigger customer.subscription.deleted`).
  - Obfuscate client-side code with Dotfuscator for free user limits.
- **Dependencies**:
  - Client: .NET 9, FFmpeg, LiveCharts.Wpf (admin portal analytics).
  - Backend: Supabase (PostgreSQL, GoTrue, Edge Functions), Stripe, SendGrid.

---

## **10. Conclusion**
**ZapCapture** is a user-friendly screen recording app with a robust, cost-effective licensing system using Supabase for premium users only. Free users operate client-side (3-minute limit, local sharing), driving conversions via Zap Mode’s simplicity and viral clip sharing (WhatsApp, Twitter, etc.) with watermarks and referral links. Premium users get unlimited recordings, system audio, editing, and cloud sharing, with automatic deactivation on subscription end via Stripe webhooks and Edge Functions. Device limits (2–3) and user ID binding prevent key leakage, managed via a WPF admin portal. Costs are minimized (~$7/month for 1,000 users, ~$107/month for 10,000), staying in Supabase’s free tier for ~5,000 users. No additional hosting is required.

For further assistance (e.g., Supabase CLI setup, C# code snippets, or additional viral features), contact the development team.

---

This PRD is ready for implementation by ** AI**, covering all requirements for **ZapCapture**. Let me know if you need specific code files, database scripts, or additional features!