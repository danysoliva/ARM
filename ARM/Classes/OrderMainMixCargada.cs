using ARM.Classes;
using System;
using System.Data.SqlClient;

public class OrderMainMixCargada
{
    public Int64 Id;
    public Int64 FpLotNumber;
    public string Code;
    public string CodeSap;
    public string ShortName;
    public int CurrentBatch;
    public int BatchMp;

    public bool RecuperarRegistro(Int64 idMix)
    {
        bool encontrado = false;
        DataOperations dp = new DataOperations();
        SqlConnection cn = new SqlConnection(dp.ConnectionStringAPMS);
        SqlCommand cmd = new SqlCommand("dbo.sp_get_header_order_in_consola", cn);
        cmd.CommandType = System.Data.CommandType.StoredProcedure;
        cmd.Parameters.AddWithValue("@id_mix", idMix);

        cn.Open();
        SqlDataReader reader = cmd.ExecuteReader();

        if (reader.Read())
        {
            Id = reader.GetInt64(reader.GetOrdinal("id"));
            FpLotNumber = reader.GetInt64(reader.GetOrdinal("fp_lot_number"));
            Code = reader.IsDBNull(reader.GetOrdinal("code")) ? "" : reader.GetString(reader.GetOrdinal("code"));
            CodeSap = reader.IsDBNull(reader.GetOrdinal("code_sap")) ? "" : reader.GetString(reader.GetOrdinal("code_sap"));
            ShortName = reader.IsDBNull(reader.GetOrdinal("short_name")) ? "" : reader.GetString(reader.GetOrdinal("short_name"));
            CurrentBatch = reader.GetInt32(reader.GetOrdinal("current_batch"));
            BatchMp = reader.IsDBNull(reader.GetOrdinal("batch_mp")) ? 0 : reader.GetInt32(reader.GetOrdinal("batch_mp"));
            encontrado = true;
        }

        reader.Close();
        cmd.Dispose();
        cn.Close();
        cn.Dispose();
        return encontrado;
    }
}