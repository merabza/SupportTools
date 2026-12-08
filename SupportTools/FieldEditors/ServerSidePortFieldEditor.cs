using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AppCliTools.CliParameters.FieldEditors;
using AppCliTools.LibDataInput;
using LibAppInstallWork;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;

namespace SupportTools.FieldEditors;

//ServerInfo-ს ServerSidePort-ის რედაქტორი. სერვისი App Settings Json Source File-ის Kestrel-ის Endpoints-ის პორტს
//უსმენს და Open Port-იც ამ პორტს ხსნის, ვერსიას კი WebAgent ServerSidePort-ზე ამოწმებს. ამიტომ ახალი პორტის შეყვანის
//შემდეგ, თუ ის ფაილში არ არის, რედაქტორი ფაილის პორტის შეცვლასაც გვთავაზობს
public sealed class ServerSidePortFieldEditor : FieldEditor<int>
{
    private readonly Func<string, bool, bool> _inputBool;
    private readonly Func<string, int, int> _inputInt;

    public ServerSidePortFieldEditor(string propertyName) : this(propertyName, Inputer.InputInt,
        (fieldName, defaultValue) => Inputer.InputBool(fieldName, defaultValue))
    {
    }

    //კონსოლიდან შეყვანა პარამეტრადაა გამოტანილი, რომ ტესტებმა თვითონ მიაწოდონ
    // ReSharper disable once ConvertToPrimaryConstructor
    internal ServerSidePortFieldEditor(string propertyName, Func<string, int, int> inputInt,
        Func<string, bool, bool> inputBool) : base(propertyName)
    {
        _inputInt = inputInt;
        _inputBool = inputBool;
    }

    public override ValueTask UpdateField(string? recordKey, object recordForUpdate,
        CancellationToken cancellationToken = default)
    {
        int oldPort = GetValue(recordForUpdate);
        int newPort = _inputInt(FieldName, oldPort);
        SetValue(recordForUpdate, newPort);
        OfferToChangeKestrelPort((recordForUpdate as ServerInfoModel)?.AppSettingsJsonSourceFileName, oldPort,
            newPort);
        return ValueTask.CompletedTask;
    }

    //ფაილში იცვლება მისი ერთადერთი პორტი, ან, თუ პორტი რამდენიმეა, ძველი ServerSidePort. 0 (ვერსია WebAgent-ით არ
    //მოწმდება) და ფაილში უკვე არსებული პორტი ფაილს არ ეხება
    private void OfferToChangeKestrelPort(string? appSettingsFileName, int oldPort, int newPort)
    {
        if (newPort <= 0 || string.IsNullOrWhiteSpace(appSettingsFileName))
        {
            return;
        }

        List<int>? ports = KestrelPortsReader.ReadFile(appSettingsFileName, out _);
        if (ports is null || ports.Contains(newPort))
        {
            return;
        }

        int portToChange;
        if (ports.Count == 1)
        {
            portToChange = ports[0];
        }
        else if (ports.Contains(oldPort))
        {
            portToChange = oldPort;
        }
        else
        {
            return;
        }

        if (!_inputBool(
                $"Kestrel endpoint port in App Settings Json Source File {appSettingsFileName} is {portToChange}. Change it to {newPort}?",
                true))
        {
            return;
        }

        string? error = KestrelPortChanger.ChangePortInFile(appSettingsFileName, portToChange, newPort);
        if (error is not null)
        {
            StShared.WriteErrorLine(error, true);
        }
    }
}
