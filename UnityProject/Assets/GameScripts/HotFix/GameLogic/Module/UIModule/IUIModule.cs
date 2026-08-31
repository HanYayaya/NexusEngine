using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace GameLogic
{
    public interface IUIModule
    {
        Action<UIBase> Injector { get; set; }

        Camera UICamera { get; }

        void ApplyScreenSafeRect(Rect safeRect);

        void SimulateIPhoneXNotchScreen();

        string GetTopWindow();

        string GetTopWindow(int layer);

        bool IsAnyLoading();

        bool HasWindow<T>();

        bool HasWindow(Type type);

        void ShowUIAsync<T>(params object[] userDatas)
            where T : UIWindow, new();

        void ShowUIAsync(Type type, params object[] userDatas);

        void ShowUI<T>(params object[] userDatas)
            where T : UIWindow, new();

        UniTask<T> ShowUIAsyncAwait<T>(params object[] userDatas)
            where T : UIWindow, new();

        void ShowUI(Type type, params object[] userDatas);

        void CloseUI<T>() where T : UIWindow;

        void CloseUI(Type type);

        void HideUI<T>() where T : UIWindow;

        void HideUI(Type type);

        void CloseAll(bool isShutDown = false);

        void CloseAllWithOut(UIWindow withOut);

        void CloseAllWithOut<T>() where T : UIWindow;

        UniTask<T> GetUIAsyncAwait<T>(
            CancellationToken cancellationToken = default)
            where T : UIWindow;

        void GetUIAsync<T>(Action<T> callback) where T : UIWindow;
    }
}
