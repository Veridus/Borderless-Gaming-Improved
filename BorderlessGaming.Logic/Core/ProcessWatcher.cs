using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using BorderlessGaming.Logic.Extensions;
using BorderlessGaming.Logic.Models;
using BorderlessGaming.Logic.System.Utilities;
using BorderlessGaming.Logic.Windows;

namespace BorderlessGaming.Logic.Core
{


    public class ProcessWatcher
    {
        private readonly Form _form;
        private CancellationTokenSource _watcherToken;
        private Action<ProcessDetails, bool> _callback;

        //Holds a list of process details 
        public List<ProcessDetails> Processes { get; }

        public bool AutoHandleFavorites { get; set; }

        private readonly object _updateLock = new object();

        // Windows whose border the user restored: favorites leave them alone until they are closed
        private readonly ConcurrentDictionary<IntPtr, bool> _restored = new ConcurrentDictionary<IntPtr, bool>();

        public ProcessWatcher(Form form)
        {
            _form = form;
            AutoHandleFavorites = true;
            Processes = new List<ProcessDetails>();
        }

        public ProcessDetails FromHandle(IntPtr hCurrentActiveWindow)
        {
            return Processes.FirstOrDefault(pd => pd.WindowHandle == hCurrentActiveWindow);
        }


        /// <summary>
        ///     A copy of the current windows that is safe to use from any thread
        /// </summary>
        public List<ProcessDetails> Snapshot()
        {
            lock (_updateLock)
            {
                return Processes.ToList();
            }
        }

        /// <summary>
        ///     Applies the given settings now, also to a window that is already borderless
        /// </summary>
        public async Task Apply(ProcessDetails pd, Favorite settings)
        {
            _restored.TryRemove(pd.WindowHandle, out _);
            pd.MadeBorderless = false;
            pd.MadeBorderlessAttempts = 0;
            await RemoveBorder(pd, settings, true);
        }

        /// <summary>
        ///     Gives the window its border back and keeps favorites from removing it again
        /// </summary>
        public void Restore(ProcessDetails pd)
        {
            _restored[pd.WindowHandle] = true;
            if (pd.MadeBorderless)
            {
                HandlePrunedProcess(pd);
            }
            Manipulation.RestoreWindow(pd);
        }

        public Task Refresh()
        {
            lock (_updateLock)
            {
                Processes.Clear();
            }
            return Task.Factory.StartNew(UpdateProcesses);
        }

        public void Start(Action<ProcessDetails, bool> callback)
        {
            _callback = callback;
            _watcherToken = new CancellationTokenSource();
            Task.Factory.StartNew(Watch, _watcherToken.Token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }

        private async void Watch()
        {
            while (!_watcherToken.IsCancellationRequested)
            {
                try
                {
                    await UpdateProcesses();
                }
                catch (Exception)
                {
                    // a window can disappear at any point; try again in the next round
                }
                if (AutoHandleFavorites)
                {
                    // check favorites against the cache
                    foreach (var pd in Snapshot())
                    {
                        if (_restored.ContainsKey(pd.WindowHandle))
                        {
                            continue;
                        }
                        try
                        {
                            foreach (var favProcess in Config.Instance.Favorites)
                            {

                                if (favProcess.Matches(pd))
                                {
                                    favProcess.IsRunning = true;
                                    favProcess.RunningId = pd.Proc.Id;
                                    await RemoveBorder(pd, favProcess);
                                }
                            }
                        }
                        catch
                        {
                            // ignored
                        }
                    }
                }
                await Task.Delay(TimeSpan.FromSeconds((Config.Instance.AppSettings.SlowWindowDetection ? 10 : 3)));
            }
        }

        /// <summary>
        ///     remove the menu, resize the window, remove border, and maximize
        /// </summary>
        public async Task RemoveBorder(ProcessDetails pd, Favorite favDetails = null, bool overrideTimeout = false)
        {
            if (favDetails != null && favDetails.DelayBorderless && overrideTimeout == false && !pd.MadeBorderless)
            {
                //Wait 10 seconds before removing the border.
                await Task.Delay(TimeSpan.FromSeconds(10));
            }

            // If a Favorite screen exists, use the Rect from that, instead
            if (favDetails?.FavScreen != null)
            {
                await RemoveBorder_ToSpecificRect(pd, PRectangle.ToRectangle(favDetails.FavScreen), favDetails,
                    true);
                return;
            }
            await Manipulation.MakeWindowBorderless(pd, _form, pd.WindowHandle, new Rectangle(), favDetails ?? Favorite.FromWindow(pd));
        }

        /// <summary>
        ///     remove the menu, resize the window, remove border, and maximize
        /// </summary>
        public async Task RemoveBorder_ToSpecificScreen(IntPtr hWnd, Screen screen, Favorite favDetails = null,
            bool overrideTimeout = false)
        {
            if (favDetails != null && favDetails.DelayBorderless && overrideTimeout == false)
            {
                //Wait 10 seconds before removing the border.
                await Task.Delay(TimeSpan.FromSeconds(10));
            }

            var pd = FromHandle(hWnd);
            await Manipulation.MakeWindowBorderless(pd, _form, hWnd, screen.Bounds, favDetails ?? Favorite.FromWindow(pd));
        }

        /// <summary>
        ///     remove the menu, resize the window, remove border, and maximize
        /// </summary>
        public async Task RemoveBorder_ToSpecificRect(IntPtr hWnd, Rectangle targetFrame, Favorite favDetails = null,
            bool overrideTimeout = false)
        {
            if (favDetails != null && favDetails.DelayBorderless && overrideTimeout == false)
            {
                //Wait 10 seconds before removing the border.
                await Task.Delay(TimeSpan.FromSeconds(10));
            }
            var pd = FromHandle(hWnd);
            await Manipulation.MakeWindowBorderless(pd, _form, hWnd, targetFrame, favDetails ?? Favorite.FromWindow(pd));
        }

        /// <summary>
        ///     Handle a removed process
        /// </summary>
        /// <param name="pd"></param>
        private void HandlePrunedProcess(ProcessDetails pd)
        {
            // If we made this process borderless at some point, then check for a favorite that matches and undo
            // some stuff to Windows.
            foreach (var fav in Config.Instance.Favorites)
            {
                if (fav.Matches(pd))
                {
                    fav.IsRunning = false;
                    if (fav.HideWindowsTaskbar)
                    {
                        Manipulation.ToggleWindowsTaskbarVisibility(Boolstate.True);
                    }
                    if (fav.HideMouseCursor)
                    {
                        Manipulation.ToggleMouseCursorVisibility(_form, Boolstate.True);
                    }
                }
            }
        }

        private async Task UpdateProcesses()
        {
            if (!AutoHandleFavorites)
            {
                if (_form != null)
                {
                    if (_form.WindowState == FormWindowState.Minimized || !_form.Visible)
                    {
                        return;
                    }
                }
            }
            foreach (var process in Snapshot())
            {
                var titleChanged = false;
                var shouldBePruned = process.ProcessHasExited;
                if (!shouldBePruned)
                {
                    var currentTitle = "";

                    if (!process.NoAccess)
                    {
                        await TaskUtilities.StartTaskAndWait(() => { currentTitle = Native.GetWindowTitle(process.WindowHandle); },
                            Config.Instance.AppSettings.SlowWindowDetection ? 10 : 2); 
                        titleChanged = process.WindowTitle != currentTitle;
                        if (titleChanged)
                        {
                            process.WindowTitle = currentTitle;
                        }
                    }
                }
                if (shouldBePruned)
                {
                    if (process.MadeBorderless)
                    {
                        HandlePrunedProcess(process);
                    }
                    _restored.TryRemove(process.LastWindowHandle, out _);
                    lock (_updateLock)
                    {
                        Processes.Remove(process);
                    }
                    _callback(process, true);
                }
                else if (titleChanged)
                {
                    // Games often set their size again together with a new title. Keep the entry, because it knows
                    // the original border, but let a favorite be applied again.
                    if (Config.Instance.Favorites.Any(fav => fav.Matches(process)))
                    {
                        process.MadeBorderless = false;
                        process.MadeBorderlessAttempts = 0;
                    }
                    _callback(process, true);
                    _callback(process, false);
                }
            }
            Native.QueryProcessesWithWindows(pd =>
            {
                try
                {
                    if (!string.IsNullOrWhiteSpace(pd?.Proc?.ProcessName))
                    {
                        if (Config.Instance.IsHidden(pd?.Proc?.ProcessName))
                        {
                            return;
                        }
                        if (Processes.Select(p => p.Proc.Id).Contains(pd.Proc.Id) &&
                            Processes.Select(p => p.WindowTitle).Contains(pd.WindowTitle))
                        {
                            return;
                        }
                        lock (_updateLock)
                        {
                            Processes.Add(pd);
                        }
                        _callback(pd, false);
                    }
                }
                catch (Exception)
                {
                    _callback(null, false);
                }
            }, Processes.Where(p => p.WindowHandle != IntPtr.Zero).Select(p => p.WindowHandle).ToList());
        }
    }
}