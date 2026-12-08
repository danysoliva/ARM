using ARM.Classes;
using ARM.Reports;
using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
//--
//using System.Windows.Forms;
//using System.Drawing;
//--
//using Npgsql;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraSplashScreen;
using S7.Net;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Timers;
using System.Windows.Forms;

namespace ARM.Production
{
    public partial class OP_Production_Orders_Planner : DevExpress.XtraEditors.XtraForm
    {
        #region Variables_Globales
        string ActiveUserCode;

        DataOperations dp = new DataOperations();
        DataTable dtOrdenes;
        DataTable dtEstructura;
        FMOP fmop = new FMOP();
        int IdMPSinStock;
        bool PermitirMontar_Orden;
        int Requisas_Abiertas;
        int Maximo_Permitidas;
        //Comentario
        Plc plc319;
        static CpuType plc319_CPUType = CpuType.S71500;
        //static string plc319_IPAddress = "192.168.12.2";//para publicar
        static string plc319_IPAddress;// = "192.168.10.2";//para pruebas


        static Int16 plc319_Rack = 0;
        static Int16 plc319_Slot = 1;

        int idOrden     = 0;
        int idMix       = 0;
        int mix_num     = 0;
        int idStructure = 0;
        int idOrdenACS  = 0;
        int idMaterial  = 0;

        Boolean material_is_manual;
        Boolean require_alarm;
        Boolean is_postpellet;
        int idBin_Structure = 0;

        String itemType     = "";
        String codigoMP     = "";
        String mix_fullCode = "";

        string sIdle = "";
        int sStatus = 0;

        #endregion

        #region Form Contructors
        public OP_Production_Orders_Planner(string ActiveUserCode)
        {
            

            InitializeComponent();
            //Modo Oscuro
            LookAndFeel.UseDefaultLookAndFeel = false;
            LookAndFeel.SetSkinStyle(SkinSvgPalette.WXI.Darkness);
            grd_Orders.LookAndFeel.ParentLookAndFeel = LookAndFeel;
            grd_Structure.LookAndFeel.ParentLookAndFeel = LookAndFeel;
            //"192.168.12.2";//para publicar
            //"192.168.10.2";//para pruebas
            string HostName = Dns.GetHostName();

            if (HostName == "7L12TV3" /*Danys Oliva*/ ||
                HostName == "D3JBB94" /*Eduardo Lopez*/||
                HostName == "6G1SST3" /*Ruben Garcia */ ||
                HostName == "CY7T2H4" /*PC Soporte La 50*/||
                HostName == "EUCEDA-PC"/*Roger Euceda*/)
            {
                plc319_IPAddress = "192.168.10.2";
            }
            else
            {
                plc319_IPAddress = "192.168.12.2";
            }

                plc319 = new Plc(plc319_CPUType, plc319_IPAddress, plc319_Rack, plc319_Slot);

            if (!plc319.IsConnected)
                plc319.Open();

            #region Screen Selection
            //if (Screen.AllScreens.Count() > 1) 
            //{
            //    switch (Screen.AllScreens.Count()) 
            //    {
            //        case 2:
            //            this.Location = Screen.AllScreens[1].WorkingArea.Location;
            //            break;
            //        case 3:
            //            this.Location = Screen.AllScreens[2].WorkingArea.Location;
            //            break;
            //        case 4:
            //            this.Location = Screen.AllScreens[3].WorkingArea.Location;
            //            break;
            //        case 5:
            //            this.Location = Screen.AllScreens[5].WorkingArea.Location;
            //            break;
            //        case 6://Configuración Actual Consola
            //            this.Location = Screen.AllScreens[4].WorkingArea.Location;
            //            break;
            //    }
            //}
            #endregion

            this.ActiveUserCode = ActiveUserCode;
            cargar_grd_ordenes();
            timerValidacionStock.Enabled = true;
            timerValidacionStock.Start();
        }
        #endregion

        #region Developer Defined Methods
        // ---------------------------------------------------------------------------------------- 
        //[ CARGA DE GRIDS ]  --------------------------------------------------------------
        private void cargar_grd_ordenes()
        {
            try
            {
                #region Parametros_SP_Entrada
                SqlCommand cmd = new SqlCommand();
                cmd.CommandType = CommandType.StoredProcedure;

                cmd.Parameters.Add(new SqlParameter("@status_ini", SqlDbType.Int));
                cmd.Parameters.Add(new SqlParameter("@status_fin", SqlDbType.Int));
                cmd.Parameters["@status_ini"].Value = 40;
                cmd.Parameters["@status_fin"].Value = 80;
                #endregion

                //grd_Orders.DataSource = null; 
                //grd_Orders.DataSource = dp.APMS_Exec_SP_Get_Data("OP_Get_Orders_Mix_by_Status", cmd);
                SqlConnection conn = new SqlConnection(dp.ConnectionStringAPMS);
                conn.Open();
                cmd.Connection = conn;
                cmd.CommandText = "OP_Get_Orders_Mix_by_Status";
                SqlDataAdapter adat = new SqlDataAdapter(cmd);

                dsARM1.OrdenesRecetas.Clear();
                adat.Fill(dsARM1.OrdenesRecetas);
                conn.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format("Ha ocurrido un error al cargar la informacion de ordenes de producción\n\nDetalle: {0}", ex.Message), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void cargar_grd_ordenes_estructuras()
        {
            try
            {
                grd_Structure.DataSource = fmop.apms_get_order_structure_per_mix(idOrden, mix_num);
                //cargar_grd_ordenes_estructuras();
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format("Ha ocurrido un error al cargar la informacion de estructura de producción\n\nDetalle: {0}", ex.Message), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void cargar_grd_comentarios() {
            try
            {
                grd_Comments.DataSource = dp.APMS_GetSelectData("SELECT cast(created_date as date) fecha, created_date hora, note as 'nota' FROM OP_Production_Orders_mix_note where order_mix_id=" + idMix).Tables[0];
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format("Ha ocurrido un error al cargar la informacion de comentarios del mezclado. \n\nDetalle: {0}", ex.Message), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }            
        }

        private void cargar_grd_eventos()
        {
            try
            {
                grd_Events.DataSource = dp.APMS_GetSelectData("SELECT cast(created_date as date) fecha, created_date hora, event as 'evento' FROM OP_Production_Orders_mix_event where order_mix_id=" + idMix).Tables[0];
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format("Ha ocurrido un error al cargar la informacion de eventos del mezclado. \n\nDetalle: {0}", ex.Message), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        //----------------------------------------------------------------------------------


        bool PermiteFinalizar(int vMixID)
        {
            bool Permite = false;
            try
            {
                string sql = @"SELECT [mix_num]
                                FROM [APMS].[dbo].[OP_Production_Orders_Main_Mix]
                                where [id] = " + vMixID;
                int mix_num = dp.APMS_Do_SmallOperationInt(sql);

                string sql2 = @"SELECT status
                                FROM [APMS].[dbo].[OP_Production_Orders_Main_Mix]
                                where [id] =  " + vMixID;
                int status = dp.APMS_Do_SmallOperationInt(sql2);

                if (mix_num == 1)
                {
                    sStatus = status;

                    //if (idle1 == false && ActiveMix1)
                    if (status == 70)
                        Permite = false;
                    else
                        Permite = true;   
                }
                if (mix_num == 2)
                {
                    sStatus = status;
                    if (status == 70)
                        Permite = false;
                    else
                        Permite = true;
                    
                }
            }
            catch (Exception ec) { throw new Exception(ec.Message); }
            return Permite;
        }


        bool PermiteSuspender(int vMixID)
        {
            bool Permite = false;
            try
            {
                //DataTable dtTEMP = new DataTable();
                //dtTEMP = dp.APMS_GetSelectData(@"SELECT Coalesce(allow_suspend,0) allow_suspend FROM [OP_Production_Orders_Main_Mix] where id=" + vMixID).Tables[0];
                //return Convert.ToBoolean(dtTEMP.Rows[0]["allow_suspend"]);
                string sql = @"SELECT [mix_num]
                                FROM [APMS].[dbo].[OP_Production_Orders_Main_Mix]
                                where [id] = "+ vMixID;
                int mix_num = dp.APMS_Do_SmallOperationInt(sql);

                string sql2 = @"SELECT status
                                FROM [APMS].[dbo].[OP_Production_Orders_Main_Mix]
                                where [id] =  " + vMixID;
                int status = dp.APMS_Do_SmallOperationInt(sql2);
                //Permite = false;

                if (mix_num == 1)
                {
                    if (plc319 == null)
                    {
                        plc319 = new Plc(plc319_CPUType, plc319_IPAddress, plc319_Rack, plc319_Slot);
                    }
                    //plc319 = new Plc(plc319_CPUType, plc319_IPAddress, plc319_Rack, plc319_Slot);

                    //if (plc319.IsConnected)
                    //{
                        if (!plc319.IsConnected)
                            plc319.Open();

                    bool idle1;// = (bool)plc319.Read("db414.dbx1.0");
                    //idle1 = Convert.ToBoolean(plc319.Read("db414.dbx1.0"));
                    object raw = plc319.Read("DB414.DBX1.0");
                    idle1 = Convert.ToBoolean(raw);

                    sIdle = Convert.ToInt32(idle1).ToString();
                    sStatus = status;

                    if (idle1 == false && status == 70)
                        Permite = true;
                    //}
                }
                if (mix_num == 2)
                {
                    plc319 = new Plc(plc319_CPUType, plc319_IPAddress, plc319_Rack, plc319_Slot);

                    //if (plc319.IsAvailable)
                    //{
                        if (!plc319.IsConnected)
                            plc319.Open();

                    bool idle2;// = (bool)plc319.Read("DB414.dbx3.0");
                    
                    idle2 = Convert.ToBoolean(plc319.Read("DB414.dbx3.0"));
                    sIdle = Convert.ToInt32(idle2).ToString();
                    sStatus = status;

                    if (idle2 == false && status == 70)
                        Permite = true;
                    //}
                }
            }
            catch (Exception ec) { throw new Exception(ec.Message);}

            //if (!Permite)
            //{
            //    DialogResult r = MessageBox.Show("No se permite desmontar el mezclado, aún hay un pesaje activo. ¿Desea Ingresar una Autorización para forzar el desmontaje?",
            //                                     "Confirmación", MessageBoxButtons.YesNo, MessageBoxIcon.Error);
            //    if (r != DialogResult.Yes)
            //        Permite = false;
            //}
            return Permite;
        }

        void registrarEvento(String evento)
        {
            Utils.Comment_Add form = new Utils.Comment_Add();
            #region Insertar Eventos
            try
            {
                #region Parametros_SP_Entrada
                SqlCommand cmd = new SqlCommand();
                cmd.CommandType = CommandType.StoredProcedure;

                cmd.Parameters.Add(new SqlParameter("@order_mix_id", SqlDbType.BigInt));
                cmd.Parameters.Add(new SqlParameter("@event", SqlDbType.VarChar));
                cmd.Parameters.Add(new SqlParameter("@created_by", SqlDbType.Int));
                cmd.Parameters["@order_mix_id"].Value = idMix;
                cmd.Parameters["@event"].Value = evento;
                cmd.Parameters["@created_by"].Value = ActiveUserCode;
                #endregion

                dp.APMS_Exec_SP_Get_Data("OP_Production_Orders_Mix_Insert_Event", cmd);
                cargar_grd_eventos();
            }
            catch (Exception) { throw; }
            #endregion
        }

        Boolean existe_MaterialSinTolva()
        {
            //Control: Si no hay registros no prosigue
            if (grdv_Structure.DataRowCount <= 0) return false;

            //Recorre grid, buscando las lineas que quedaron con la columna en blanco o null
            for (int i = 0; i < grdv_Structure.DataRowCount; i++)
            {
                DataRow row = grdv_Structure.GetDataRow(i);
                if (Convert.ToInt32(row["bin_id"]) == 0 && !Convert.ToBoolean(row["material_is_manual"]))
                    return true;
            }
            return false;
        }


        /// <summary>
        /// Cambia Status a los MIX de las OP
        /// </summary>
        /// <param name="order_mix_id">Numero de la Orden de Producción</param>
        /// <param name="mix_num">1=Primer Mesclado, 2=Segundo Mesclado</param>
        /// <param name="status">50=Activar, 60=Suspender</param>
        void setStatus_OP_mix(int mix_id, int status)    // Seteando Status de MIX de OP ..
        {
            //if (status != 50 & status != 60 & status != 95) return;
            try
            {
                #region Parametros_SP_Entrada
                SqlCommand cmd = new SqlCommand();
                cmd.CommandType = CommandType.StoredProcedure;

                cmd.Parameters.Add(new SqlParameter("@mix_id", SqlDbType.Int));
                cmd.Parameters.Add(new SqlParameter("@status", SqlDbType.Int));
                cmd.Parameters["@mix_id"].Value = mix_id;
                cmd.Parameters["@status"].Value = status;
                #endregion

                dp.APMS_Exec_SP_Get_Data("OP_Set_Mix_Status_by_MixID", cmd);
            }
            catch (Exception ec)
            {
                MessageBox.Show(ec.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error); 
            }
        }

        void set_active_mix_OP_mix(int mix_id, int status)    // Seteando Status Active_mix MIX de OP ..
        {
            try
            {
                #region Parametros_SP_Entrada
                SqlCommand cmd = new SqlCommand();
                cmd.CommandType = CommandType.StoredProcedure;

                cmd.Parameters.Add(new SqlParameter("@mix_id", SqlDbType.Int));
                cmd.Parameters.Add(new SqlParameter("@status", SqlDbType.Int));
                cmd.Parameters["@mix_id"].Value = mix_id;
                cmd.Parameters["@status"].Value = status;
                #endregion

                //Gestion de micros mediante recetario con plc
                try
                {
                    //plc319 = new Plc(plc319_CPUType, plc319_IPAddress, plc319_Rack, plc319_Slot);

                    if (plc319.IsAvailable)
                    {
                        if (!plc319.IsConnected)
                            plc319.Open();
                        else
                            return;

                        //Obtener en que mezclado estan las tolvas adicionales WL7 y WL8
                        bool wl7_wl8_al_primero = (bool)plc319.Read("db567.dbx0.2");

                        //Definimos el id Mezclado donde se va a guardar
                        int wl7_wl8_position = 2;

                        if (wl7_wl8_al_primero)//true primer mezclado
                            wl7_wl8_position = 1;

                        //Vamos a leer el bit
                        bool check_micro_in_mix1 = (bool)plc319.Read("db536.dbx0.2");
                        if (check_micro_in_mix1)
                        {
                            //Obtener el mix num
                            //int mix_num = dp.APMS_Do_SmallOperationInt("SELECT [mix_num] FROM [dbo].[OP_Production_Orders_Main_Mix] where id = " + mix_id);
                            int order_id = dp.APMS_Do_SmallOperationInt("SELECT [order_id] FROM [APMS].[dbo].[OP_Production_Orders_Main_Mix] where id = " + mix_id);

                            //Update Order Mixta
                            dp.APMS_Do_SmallOperation("UPDATE [dbo].[OP_Production_Orders_Main_Mix] SET [mixta] = 1, [bin_add_position] = " +
                                                     Convert.ToInt32(wl7_wl8_al_primero ? 1 : 0) + " WHERE [order_id] = " + order_id);
                            //dp.APMS_Do_SmallOperation("UPDATE [dbo].[OP_Production_Orders_Main_Mix] SET [mixta] = 1, [bin_add_position] = " + 
                            //                          wl7_wl8_al_primero + " WHERE [order_id] = " + order_id + " and mix_num = 1;");
                        }
                        else
                        {
                            //Obtener el mix num
                            //int mix_num = dp.APMS_Do_SmallOperationInt("SELECT [mix_num] FROM [dbo].[OP_Production_Orders_Main_Mix] where id = " + mix_id);
                            int order_id = dp.APMS_Do_SmallOperationInt("SELECT [order_id] FROM [APMS].[dbo].[OP_Production_Orders_Main_Mix] where id = " + mix_id);

                            //Update Order NO Mixta
                            dp.APMS_Do_SmallOperation("UPDATE [dbo].[OP_Production_Orders_Main_Mix] SET [mixta] = 0, [bin_add_position] = " +
                                                        Convert.ToInt32(wl7_wl8_al_primero ? 1 : 0) + " WHERE [order_id] = " + order_id);
                            //dp.APMS_Do_SmallOperation("UPDATE [dbo].[OP_Production_Orders_Main_Mix] SET [mixta] = 0, [bin_add_position] = "+ 
                            //                            wl7_wl8_al_primero +" WHERE [order_id] = " + order_id + " and mix_num = 1;");
                        }

                        //Udpate de las tolvas nuevas
                        if (wl7_wl8_al_primero)
                        {
                            //Vamos a setear en el mix A
                            int order_id = dp.APMS_Do_SmallOperationInt("SELECT [order_id] FROM [APMS].[dbo].[OP_Production_Orders_Main_Mix] where id = " + mix_id);
                            string query_up = "EXEC	[dbo].[st_order_update_mix_wl7_wl8] @order_id = " + order_id + ",@mix_num = 1";
                            dp.APMS_Do_SmallOperation(query_up);
                        }
                        else
                        {
                            //Vamos a setear en el mix B
                            int order_id = dp.APMS_Do_SmallOperationInt("SELECT [order_id] FROM [APMS].[dbo].[OP_Production_Orders_Main_Mix] where id = " + mix_id);
                            string query_up = "EXEC	[dbo].[st_order_update_mix_wl7_wl8] @order_id = " + order_id + ",@mix_num = 2";
                            dp.APMS_Do_SmallOperation(query_up);
                        }
                    }
                }
                catch (Exception ex)
                {
                    //SEND E-MAIL Message on Service Failure.
                    MessageBox.Show("Detalle del Error: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }

                dp.APMS_Exec_SP_Get_Data("OP_Set_activeMix_sts_by_MixID", cmd);
            }
            catch (Exception) 
            { 
                throw; 
            }
        }

        void set_allow_suspend_OP_mix(int mix_id, int status)    // Seteando Status allow_suspend MIX de OP ..
        {
            try
            {
                #region Parametros_SP_Entrada
                SqlCommand cmd = new SqlCommand();
                cmd.CommandType = CommandType.StoredProcedure;

                cmd.Parameters.Add(new SqlParameter("@mix_id", SqlDbType.Int));
                cmd.Parameters.Add(new SqlParameter("@status", SqlDbType.Int));
                cmd.Parameters["@mix_id"].Value = mix_id;
                cmd.Parameters["@status"].Value = status;
                #endregion

                dp.APMS_Exec_SP_Get_Data("OP_Set_allow_suspend_sts_by_MixID", cmd);
            }
            catch (Exception) { throw; }
        }


        /// <summary>
        /// Revisa si ya existe un MIX de la OP con status indicado
        /// </summary>
        /// <param name="order_id">Numero de OP</param>
        /// <param name="mix_num">1=Primer Mesclado, 2=Segundo Mesclado</param>
        /// <param name="status">50=Activado, 60=Suspendido</param>
        /// <returns></returns>
        bool existenOP_Mix_Status(int mix_num, int status)    // Existe Mesclado con STS ..
        {
            #region query
            String query = String.Format(@"SELECT Count(*) cantidad FROM OP_Production_Orders_Main_Mix where mix_num= {0} and status= {1}"
                , mix_num
                , status
                );
            #endregion

            DataTable dtTEMP = new DataTable();
            dtTEMP = dp.APMS_GetSelectData(query).Tables[0];

            return (Convert.ToInt32(dtTEMP.Rows[0]["cantidad"]) > 0 ? true : false);
        }

        int getStatus_OP_mix(int vMixID)    // Existe Mesclado con STS ..
        {
            try
            {
                #region Parametros_SP_Entrada
                SqlCommand cmd = new SqlCommand();
                cmd.CommandType = CommandType.StoredProcedure;

                cmd.Parameters.Add(new SqlParameter("@mix_id", SqlDbType.Int));
                cmd.Parameters["@mix_id"].Value = idMix;
                #endregion

                DataTable dtTEMP = dp.APMS_Exec_SP_Get_Data("OP_Get_Mix_Status_by_MixID", cmd);
                return Convert.ToInt32(dtTEMP.Rows[0]["status"]); 
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format("Ha ocurrido un error al cargar la informacion de ordenes de producción\n\nDetalle: {0}", ex.Message), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return -1;
            }
        }

        int getStatus_activeMix_Sts_mix(int vMixID)    // Existe Mesclado con STS ..
        {
            try
            {
                #region Parametros_SP_Entrada
                SqlCommand cmd = new SqlCommand();
                cmd.CommandType = CommandType.StoredProcedure;

                cmd.Parameters.Add(new SqlParameter("@mix_id", SqlDbType.Int));
                cmd.Parameters["@mix_id"].Value = idMix;
                #endregion

                DataTable dtTEMP = dp.APMS_Exec_SP_Get_Data("OP_Get_activeMix_sts_by_MixID", cmd);
                return Convert.ToInt32(dtTEMP.Rows[0]["active_mix"]);
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format("Ha ocurrido un error al leer el active_mix del mezclado.\n\nDetalle: {0}", ex.Message), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return -1;
            }

        }

        #endregion
        // ------------------------------------------------------------------------------------------------------------------------------------ 
        #region Form Events




        //[Grid Eventos]--------------------------------------------------------------------------------
        private void gridView1_FocusedRowChanged(object sender, DevExpress.XtraGrid.Views.Base.FocusedRowChangedEventArgs e)
        {
            try
            {
                #region Aginando idMix, idOrden, mix_num
                if (e.FocusedRowHandle >= 0)
                {

                    idOrden      = int.Parse(grdv_Orders.GetDataRow(e.FocusedRowHandle)["order_id"].ToString());
                    idMix        = int.Parse(grdv_Orders.GetDataRow(e.FocusedRowHandle)["mix_id"].ToString());
                    mix_num      = int.Parse(grdv_Orders.GetDataRow(e.FocusedRowHandle)["mix_num"].ToString());
                    idOrdenACS   = int.Parse(grdv_Orders.GetDataRow(e.FocusedRowHandle)["acs_id"].ToString());
                    mix_fullCode = grdv_Orders.GetDataRow(e.FocusedRowHandle)["mix_fullCode"].ToString();

                    grp_Structure.Text = string.Format("Estructura Mezclado: {0}", grdv_Orders.GetDataRow(e.FocusedRowHandle)["mix_fullCode"].ToString());

                    cargar_grd_ordenes_estructuras();
                    cargar_grd_comentarios();
                    cargar_grd_eventos();
                    CargarOrdenMicros(idOrden);
                }
                #endregion
            }
            catch { }
        }

        private void CargarOrdenMicros(int idOrden)
        {
            try
            {
                DataOperations op = new DataOperations();
                SqlConnection Conn = new SqlConnection(op.ConnectionStringAPMS);
                Conn.Open();
                SqlCommand cmd = new SqlCommand("sp_get_detalle_orden_pesaje_micros_interfacev3", Conn);
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.Parameters.AddWithValue("@orden_id",idOrden);
                SqlDataAdapter adat = new SqlDataAdapter(cmd);
                dsARM1.detalle_micros.Clear();
                adat.Fill(dsARM1.detalle_micros);
            }
            catch (Exception ec)
            {
                MessageBox.Show(ec.Message);
            }
        }

        private void gridView1_RowStyle(object sender, DevExpress.XtraGrid.Views.Grid.RowStyleEventArgs e)
        {
            #region AutorRow_Color_Diferente
            //if (e.RowHandle == DevExpress.XtraGrid.GridControl.AutoFilterRowHandle)
            //{
            //    e.Appearance.BackColor = Color.FromArgb(200, 255, 255, 204);
            //}
            if (e.RowHandle == DevExpress.XtraGrid.GridControl.AutoFilterRowHandle)
            {
                var view = (DevExpress.XtraGrid.Views.Grid.GridView)sender;
                Color fondo = DevExpress.Skins.CommonSkins
                    .GetSkin(view.GridControl.LookAndFeel)
                    .Colors.GetColor(DevExpress.Skins.CommonColors.Control);
                if (fondo.GetBrightness() < 0.5f)
                {
                    e.Appearance.BackColor = Color.FromArgb(56, 64, 78);
                    e.Appearance.ForeColor = Color.FromArgb(230, 232, 235);
                }
                else
                {
                    e.Appearance.BackColor = Color.FromArgb(200, 255, 255, 204);
                    e.Appearance.ForeColor = Color.Black;
                }
                e.HighPriority = true;
            }
            #endregion
        }

        private void gridView2_RowStyle(object sender, DevExpress.XtraGrid.Views.Grid.RowStyleEventArgs e)
        {
            #region AutorRow_Color_Diferente
            //if (e.RowHandle == DevExpress.XtraGrid.GridControl.AutoFilterRowHandle)
            //{
            //    e.Appearance.BackColor = Color.FromArgb(200, 255, 255, 204);
            //}

            if (e.RowHandle == DevExpress.XtraGrid.GridControl.AutoFilterRowHandle)
            {
                var view = (DevExpress.XtraGrid.Views.Grid.GridView)sender;
                Color fondo = DevExpress.Skins.CommonSkins
                    .GetSkin(view.GridControl.LookAndFeel)
                    .Colors.GetColor(DevExpress.Skins.CommonColors.Control);
                if (fondo.GetBrightness() < 0.5f)
                {
                    e.Appearance.BackColor = Color.FromArgb(56, 64, 78);
                    e.Appearance.ForeColor = Color.FromArgb(230, 232, 235);
                }
                else
                {
                    e.Appearance.BackColor = Color.FromArgb(200, 255, 255, 204);
                    e.Appearance.ForeColor = Color.Black;
                }
                e.HighPriority = true;
            }
            #endregion
        }

        private void grdv_Structure_FocusedRowChanged(object sender, DevExpress.XtraGrid.Views.Base.FocusedRowChangedEventArgs e)
        {
            #region Aginando idStructure
            if (e.FocusedRowHandle >= 0)
            {
                idStructure        = int.Parse(grdv_Structure.GetDataRow(e.FocusedRowHandle)["record_id"].ToString());
                idBin_Structure    = int.Parse(grdv_Structure.GetDataRow(e.FocusedRowHandle)["bin_id"].ToString());
                material_is_manual = Convert.ToBoolean(grdv_Structure.GetDataRow(e.FocusedRowHandle)["material_is_manual"]);
                require_alarm      = Convert.ToBoolean(grdv_Structure.GetDataRow(e.FocusedRowHandle)["require_alarm"]);
                is_postpellet      = Convert.ToBoolean(grdv_Structure.GetDataRow(e.FocusedRowHandle)["is_postpellet"]);
                idMaterial         = Convert.ToInt32(grdv_Structure.GetDataRow(e.FocusedRowHandle)["item_id"]);
                itemType           = (grdv_Structure.GetDataRow(e.FocusedRowHandle)["item_type"]).ToString();
                codigoMP           = (grdv_Structure.GetDataRow(e.FocusedRowHandle)["item_code"]).ToString();
                //bool a = grdv_Structure.Columns["post_pellet_cant"].OptionsColumn.AllowEdit;
            }
            #endregion
        }
        //----------------------------------------------------------------------------------------------



        //----------------------------------------------------------------------------------------------
        private void btn_Actualizar_ItemClick(object sender, DevExpress.XtraBars.ItemClickEventArgs e)
        {
            cargar_grd_ordenes();
            cargar_grd_ordenes_estructuras();
            cargar_grd_comentarios();
            cargar_grd_eventos();

           //set_active_mix_OP_mix(14954, 70);
            
        }

        private void btn_Activar_ItemClick(object sender, DevExpress.XtraBars.ItemClickEventArgs e)
        {
            // Solo se activaran los que active_mix=0 y que status=50 o
            // status=60
       
            //setStatus_OP_mix(idMix, 70);
            if (PermitirMontar(idMix) == 0)
            {
                if (grdv_Orders.GetVisibleIndex(grdv_Orders.FocusedRowHandle) <= 0) return;      // Nuevo 2017-03-06
                if (Convert.ToInt32(grdv_Orders.RowCount) <= 0) return;


                String mensaje = "";
                int mixStatus = getStatus_OP_mix(idMix);

                //if (mixStatus == 95) mensaje = "La orden no se puede activar, tiene estado finalizado manual.";
                //if (mixStatus == 90) mensaje = "La orden no se puede activar, tiene estado finalizado automático.";
                //if (getStatus_OP_mix(idMix) == 50)     mensaje = "La orden ya se encuentra activa.";
                //if (getStatus_OP_mix(idMix) > 60)      mensaje = "La orden no se puede activar, ya está en proceso."; 
                if (existenOP_Mix_Status(mix_num, 70)) mensaje = "No se puede activar, hay otro mezclado activo.";      // Nuevo 2017-03-06
                if (mensaje == "" & getStatus_activeMix_Sts_mix(idMix) == 1) mensaje = "El mezclado ya se encuentra activo.";
                if (mensaje == "" & mixStatus != 50 & mixStatus != 60) mensaje = "El estado del mezclado no permite activar.";
                if (mensaje == "" & existe_MaterialSinTolva()) mensaje = "El mezclado tiene un material sin tolva asignada.\nDebe marcar como manual en caso que sea así.";

                if (mensaje != "")
                {
                    MessageBox.Show(mensaje, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    registrarEvento("[Activando] " + mensaje);
                    btn_Actualizar.PerformClick();
                    return;
                }


                //Validacion 6 Requisas


                try
                {
                    SqlConnection connection = new SqlConnection(dp.ConnectionStringLOSA);
                    connection.Open();
                    SqlCommand cmd = new SqlCommand("sp_get_validacion_requisas_abiertas_montar_orden_PRD", connection);
                    cmd.CommandType = CommandType.StoredProcedure;
                    SqlDataReader dr = cmd.ExecuteReader();
                    if (dr.Read())
                    {
                        PermitirMontar_Orden = dr.GetBoolean(0);
                        Requisas_Abiertas = dr.GetInt32(1);
                        Maximo_Permitidas = dr.GetInt32(2);
                    }
                    dr.Close();
                    connection.Close();
                }
                catch (Exception ex)
                {
                    CajaDialogo.Error(ex.Message);
                }

                if (PermitirMontar_Orden == false)
                {
                    //if (PermitirMontar_Orden == false)
                    //{
                    frmMensajeProduccion frm = new frmMensajeProduccion(Requisas_Abiertas, Maximo_Permitidas);
                    frm.ShowDialog();
                    return;

                    //}
                }

                DialogResult resultado = MessageBox.Show("¿Esta realmente seguro?", "Confirmación", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (resultado != System.Windows.Forms.DialogResult.Yes) return;

                #region Wait Window...
                SplashScreenManager.ShowForm(typeof(WaitForm1));
                Thread.Sleep(100);
                SplashScreenManager.CloseForm();
                #endregion

                if (plc319 == null)
                {
                    plc319 = new Plc(plc319_CPUType, plc319_IPAddress, plc319_Rack, plc319_Slot);
                }

                set_active_mix_OP_mix(idMix, 70);    // active_mix= 1

                //Escribir los set point
                OP_Production_Orders_Main_Mix MainMix = new OP_Production_Orders_Main_Mix();
                //Escribir el lote a los bines para el guardado PLC.
                if (MainMix.RecuperarRegistro(idMix))
                {
                    EscribirLotePT(MainMix.fp_lot_number);

                    //Escribir el encabezado
                    OrderMainMixCargada OrderH = new OrderMainMixCargada();
                    if (OrderH.RecuperarRegistro(idMix))
                    {
                        if(EscribirHeaderEnPlc(idMix, MainMix.mix_num))
                        {
                            //Escribir las lineas
                            switch (MainMix.mix_num)
                            {
                                case 1:
                                    //Lineas en los bines del mix 1
                                    EnviarOrdenAlPlc(MainMix.order_id, 1);
                                    break;
                                case 2:
                                    //Lineas en los bines del mix 2
                                    EnviarOrdenAlPlc(MainMix.order_id, 2);
                                    break;
                                default:

                                    break;
                            }

                            if (plc319 != null)
                            {
                                if (plc319.IsConnected)
                                {
                                    if (MainMix.mix_num == 1)
                                    {
                                        //Muestra la leyenda mix activo 1
                                        plc319.Write("DB557.DBX0.0", true);

                                        //receta cargada mix 1 DB438.DBX169.0
                                        plc319.Write("DB438.DBX169.0", true);
                                    }
                                    if (MainMix.mix_num == 2)
                                    {
                                        //Muestra la leyenda mix activo 2
                                        plc319.Write("DB557.DBX0.1", true);

                                        //receta cargada mix 2 DB438.DBX169.1
                                        plc319.Write("DB438.DBX169.1", true);
                                    }
                                }
                            }
                            
                        }
                    }
                }

                

                registrarEvento("[Activando] Enviado a producir correctamente.");
                //btn_Actualizar.PerformClick();
                IdMPSinStock = 0;


                cargar_grd_ordenes();
                cargar_grd_ordenes_estructuras();
                cargar_grd_comentarios();
                cargar_grd_eventos();

                
            }
            else
            {
                MateriaPrima mp1 = new MateriaPrima();
                if (mp1.RecuperarRegistro(IdMPSinStock))
                {
                    MessageBox.Show("No hay Inventario en la Bodega BG018 (Producción), de la Materia Prima: " + mp1.ItemCode + " - " + mp1.Nombre + ". " +
                                    "No se permite operar una orden sin inventario en Kardex en BG018!"
                                   ,"Error", MessageBoxButtons.OK, MessageBoxIcon.Error);

                }
                
            }
        }

        public bool EscribirHeaderEnPlc(Int64 idMix, int mixNum)
        {
            OrderMainMixCargada header = new OrderMainMixCargada();
            if (!header.RecuperarRegistro(idMix))
                return false;

            if (plc319 == null || !plc319.IsConnected)
                return false;

            if (!plc319.IsConnected)
                plc319.Open();
            else
                return false;

            int offMix;
            int offCode;
            int offItem;
            int offName;
            int offBatch;
            int offCurrent;
            int offLote;

            if (mixNum == 1)
            {
                offMix = 0;
                offCode = 4;
                offItem = 22;
                offName = 34;
                offBatch = 66;
                offCurrent = 68;
                offLote = 70;

            }
            else if (mixNum == 2)
            {
                offMix = 74;
                offCode = 78;
                offItem = 96;
                offName = 108;
                offBatch = 140;
                offCurrent = 142;
                offLote = 144;

            }
            else
                return false;

            int db = 864;

            //plc319.Write(DataType.DataBlock, db, offMix, header.Id);
            plc319.Write(DataType.DataBlock, db, offMix, Convert.ToInt32(idMix));
            EscribirStringS7(plc319, db, offCode, 10, header.Code);
            EscribirStringS7(plc319, db, offItem, 10, header.CodeSap);
            EscribirStringS7(plc319, db, offName, 30, header.ShortName);
            plc319.Write(DataType.DataBlock, db, offBatch, (short)header.CurrentBatch);
            plc319.Write(DataType.DataBlock, db, offCurrent, (short)header.BatchMp);
            plc319.Write(DataType.DataBlock, db, offLote, Convert.ToInt32(header.FpLotNumber));
            return true;
        }


        static void EscribirStringS7(Plc plc, int db, int offset, int maxLen, string texto)
        {
            if (texto == null)
                texto = "";
            if (texto.Length > maxLen)
                texto = texto.Substring(0, maxLen);

            byte[] buffer = new byte[maxLen + 2];
            buffer[0] = (byte)maxLen;
            buffer[1] = (byte)texto.Length;

            int i;
            for (i = 0; i < texto.Length; i++)
                buffer[i + 2] = (byte)texto[i];

            plc.WriteBytes(DataType.DataBlock, db, offset, buffer);
        }



        public bool EnviarOrdenAlPlc(Int64 orderId, int id_mix)
        {
            bool result = false;
            //plc319 = new Plc(plc319_CPUType, plc319_IPAddress, plc319_Rack, plc319_Slot);

            if (!plc319.IsConnected)
                plc319.Open();

            if (plc319 == null || !plc319.IsConnected)
                throw new InvalidOperationException("El PLC no está conectado.");

            DataOperations dp = new DataOperations();
            SqlConnection cn = new SqlConnection(dp.ConnectionStringAPMS);
            SqlCommand cmd = new SqlCommand("dbo.[sp_get_estructura_mix_for_plc]", cn);
            cmd.CommandType = System.Data.CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@order_id", orderId);
            cmd.Parameters.AddWithValue("@mix_num", id_mix);

            System.Collections.Generic.List<BinKg> filas = new System.Collections.Generic.List<BinKg>();
            try
            {
                cn.Open();
                SqlDataReader reader = cmd.ExecuteReader();
                int iDb = reader.GetOrdinal("db");
                int iKg = reader.GetOrdinal("kg_batch");
                int iMix = reader.GetOrdinal("mix_num");
                int iBin = reader.GetOrdinal("bin_id");
                int iCode = reader.GetOrdinal("bin_code");

                while (reader.Read())
                {
                    if (reader.IsDBNull(iDb) || reader.IsDBNull(iKg))
                        continue;

                    BinKg fila = new BinKg();
                    fila.Direccion = reader.GetString(iDb);
                    fila.Kg = reader.GetDecimal(iKg);
                    fila.MixNum = reader.GetInt32(iMix);
                    fila.BinId = reader.IsDBNull(iBin) ? (int?)null : reader.GetInt32(iBin);
                    fila.BinCode = reader.IsDBNull(iCode) ? null : reader.GetString(iCode);
                    filas.Add(fila);
                }

                reader.Close();
                cmd.Dispose();

                SqlCommand ins = new SqlCommand(
                    "INSERT INTO dbo.OP_PLC_Set_Point_Mezclados (order_id, mix_num, bin_id, bin_code, db, kg_batch) " +
                    "VALUES (@order_id, @mix_num, @bin_id, @bin_code, @db, @kg_batch)", cn);
                ins.Parameters.Add("@order_id", System.Data.SqlDbType.Int);
                ins.Parameters.Add("@mix_num", System.Data.SqlDbType.Int);
                ins.Parameters.Add("@bin_id", System.Data.SqlDbType.Int);
                ins.Parameters.Add("@bin_code", System.Data.SqlDbType.VarChar, 20);
                ins.Parameters.Add("@db", System.Data.SqlDbType.NVarChar, 20);
                ins.Parameters.Add("@kg_batch", System.Data.SqlDbType.Decimal);

                int i;
                for (i = 0; i < filas.Count; i++)
                {
                    BinKg fila = filas[i];
                    int db;
                    int offset;
                    ParseDbD(fila.Direccion, out db, out offset);
                    //plc319.Write(DataType.DataBlock, db, offset, (float)fila.Kg);

                    byte[] datos = BitConverter.GetBytes((float)fila.Kg);
                    Array.Reverse(datos);
                    plc319.WriteBytes(DataType.DataBlock, db, offset, datos);

                    //Solo para validar que se escribio el valor en la db en la variable "valor"
                    byte[] leido = plc319.ReadBytes(DataType.DataBlock, db, offset, 4);
                    Array.Reverse(leido);
                    float valor = BitConverter.ToSingle(leido, 0);

                    ins.Parameters["@order_id"].Value = orderId;
                    ins.Parameters["@mix_num"].Value = fila.MixNum;
                    ins.Parameters["@bin_id"].Value = fila.BinId.HasValue ? (object)fila.BinId.Value : DBNull.Value;
                    ins.Parameters["@bin_code"].Value = fila.BinCode == null ? (object)DBNull.Value : fila.BinCode;
                    ins.Parameters["@db"].Value = fila.Direccion;
                    ins.Parameters["@kg_batch"].Value = fila.Kg;
                    ins.ExecuteNonQuery();
                    result = true;
                }

                ins.Dispose();
                cn.Close();
                cn.Dispose();
            }
            catch (Exception ex)
            {
                CajaDialogo.Error(ex.Message);
            }
            return result;
        }

        class BinKg
        {
            public string Direccion;
            public decimal Kg;
            public int MixNum;
            public int? BinId;
            public string BinCode;
        }

        // "DB403.DBD22" -> DB 403, byte 22
        static void ParseDbD(string direccion, out int db, out int offset)
        {
            string[] partes = direccion.Split('.');
            if (partes.Length != 2
                || !partes[0].StartsWith("DB", StringComparison.OrdinalIgnoreCase)
                || !partes[1].StartsWith("DBD", StringComparison.OrdinalIgnoreCase))
                throw new FormatException("Dirección no válida: " + direccion);
            db = int.Parse(partes[0].Substring(2));
            offset = int.Parse(partes[1].Substring(3));
        }


        private void EscribirLotePT(int lotePT)
        {
            try
            {
                //plc319 = new Plc(plc319_CPUType, plc319_IPAddress, plc319_Rack, plc319_Slot);

                if (!plc319.IsConnected)
                    plc319.Open();

                // INT de Siemens (DBW) es de 16 bits.
                ushort lote = Convert.ToInt16(lotePT).ConvertToUshort();

                string[] direccionesLote =
                {
                    "db831.dbw2",    // FD1_Lote
                    "db831.dbw10",   // FD2_Lote
                    "db831.dbw18",   // FD3_Lote
                    "db831.dbw26",   // FD4_Lote
                    "db831.dbw34",   // FD5_Lote
                    "db831.dbw42",   // FD6_Lote
                    "db831.dbw50",   // FD7_Lote
                    "db831.dbw58",   // FD8_Lote
                    "db831.dbw66",   // FD9_Lote
                    "db831.dbw74",   // FD10_Lote
                    "db831.dbw82",   // FD11_Lote
                    "db831.dbw90",   // FD12_Lote
                    "db831.dbw98",   // FD13_Lote
                    "db831.dbw106",  // FD14_Lote
                    "db831.dbw114",  // FD15_Lote
                    "db831.dbw122",  // FD16_Lote
                    "db831.dbw130",  // FD17_Lote
                    "db831.dbw138",  // SD1_Lote
                    "db831.dbw146",  // SD2_Lote
                    "db831.dbw154",  // SD3_Lote
                    "db831.dbw162",  // WL1_M2_Lote
                    "db831.dbw170",  // WL2_M2_Lote
                    "db831.dbw178",  // WL3_M2_Lote
                    "db831.dbw186",  // WL4_M2_Lote
                    "db831.dbw194",  // WL5_M2_Lote
                    "db831.dbw202",  // WL6_M2_Lote
                    "db831.dbw210",  // WL1_M1_Lote
                    "db831.dbw218",  // WL2_M1_Lote
                    "db831.dbw226",  // WL3_M1_Lote
                    "db831.dbw234",  // WL4_M1_Lote
                    "db831.dbw242",  // WL5_M1_Lote
                    "db831.dbw250",  // WL6_M1_Lote
                    "db831.dbw258",  // FYLAX_Lote
                    "db831.dbw266",  // WL7_M2_Lote
                    "db831.dbw274",  // WL8_M2_Lote
                    "db831.dbw282",  // WL7_M1_Lote
                    "db831.dbw290",  // WL8_M1_Lote
                    "db831.dbw298",  // ACEITE_1_Lote
                    "db831.dbw306",  // Aceite_2_lote
                    "db831.dbw314",  // ACEITE_3_Lote
                    "db831.dbw322",  // ACEITE_4_Lote
                    "db831.dbw330",  // Colina_Lote
                    "db831.dbw338",  // Agua_1_Lote
                    "db831.dbw346",  // Agua_2_Lote
                    "db831.dbw354",  // Fylax_Interno_Lote
                    "db831.dbw362",  // C1_Tanque_2_Lote
                    "db831.dbw370",  // C1_Tanque_3_Lote
                    "db831.dbw378",  // C1_Tanque_5_Lote
                    "db831.dbw386",  // C1_Hacienda_Lote
                    "db831.dbw394",  // C2_Tanque_2_Lote
                    "db831.dbw402",  // C2_Tanque_3_Lote
                    "db831.dbw410",  // C2_Tanque_5_Lote
                    "db831.dbw418",  // C2_Hacienda_Lote
                    "db831.dbw426"   // Lecitina_Lote
                };

                foreach (string direccion in direccionesLote)
                    plc319.Write(direccion, lote);
            }
            catch (Exception ex)
            {
                MessageBox.Show("No se pudo escribir el lote PT en el PLC.\n\nDetalle: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private int PermitirMontar(Int64 pIdMainMix)
        {
            int idmp_ = 0;
            try
            {
                DataOperations dp = new DataOperations();
                SqlConnection con = new SqlConnection(dp.ConnectionStringAPMS);
                con.Open();

                SqlCommand cmd = new SqlCommand("sp_get_activate_suspension_order_out_stock_scada", con);
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.Parameters.AddWithValue("@id_main_mix", pIdMainMix);
                IdMPSinStock = idmp_ = Convert.ToInt32(cmd.ExecuteScalar());
                con.Close();
            }
            catch (Exception ec)
            {
                MessageBox.Show(ec.Message);
            }
            return idmp_;
        }

        private void btn_Suspender_ItemClick(object sender, DevExpress.XtraBars.ItemClickEventArgs e)
        {
            if (Convert.ToInt32(grdv_Orders.RowCount) <= 0) return;

            string mensaje = "";
            if (getStatus_OP_mix(idMix)== 60) mensaje = "La orden ya está en estado suspendido.";
            //if (getStatus_activeMix_Sts_mix(idMix) == 0) mensaje = "El mezclado no está activo, no se puede suspender.";
            if (!PermiteSuspender(idMix))                mensaje = "El mezclado no permite suspender. El mezclado aun esta activo!!\n"+
                                                                    "El valor de idle es: " + sIdle + "\n" +
                                                                    "El valor de status es: " + sStatus;

            if (getStatus_OP_mix(idMix) != 70)           mensaje = "El estado del mezclado no permite suspender.";
            //if (!ValidarMezcladoPermiteSuspender(idMix)) mensaje = "El estado del mezclado no permite suspender.";

            if (mensaje != "")
            {
                MessageBox.Show(mensaje, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                registrarEvento("[Suspendiendo] " + mensaje);
                btn_Actualizar.PerformClick();
                return;
            }

            DialogResult resultado = MessageBox.Show("¿Esta realmente seguro?", "Confirmación", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (resultado != System.Windows.Forms.DialogResult.Yes) return;


            if (plc319 == null)
            {
                plc319 = new Plc(plc319_CPUType, plc319_IPAddress, plc319_Rack, plc319_Slot);
            }

            setStatus_OP_mix(idMix, 60);
            //set_active_mix_OP_mix(idMix, 0);    // active_mix= 0

            OP_Production_Orders_Main_Mix MainMix = new OP_Production_Orders_Main_Mix();
            //Escribir el lote a los bines para el guardado PLC.
            if (MainMix.RecuperarRegistro(idMix))
            {
                if (ResetHeaderEnPlc(idMix,MainMix.mix_num))
                {
                    //Reseteamos los set points de los mezclados 
//                    OP_Production_Orders_Main_Mix MainMix = new OP_Production_Orders_Main_Mix();
                    //if (MainMix.RecuperarRegistro(idMix))
                    //{
                        SuspenderY_Reset_SetPoints(MainMix.order_id, MainMix.mix_num);
                    //}

                    //Etiquetas de receta cargada, las apagamos 
                    if (MainMix.mix_num == 1)
                    {
                        plc319.Write("DB438.DBX169.0", false);
                    }

                    if (MainMix.mix_num == 2)
                    {
                        plc319.Write("DB438.DBX169.1", false);
                    }

                    
                }
            }

            

            registrarEvento("[Suspendiendo] Mezclado suspendido correctamente.");

            #region Wait Window...
            SplashScreenManager.ShowForm(typeof(WaitForm1));
            Thread.Sleep(200);
            SplashScreenManager.CloseForm();
            #endregion

            btn_Actualizar.PerformClick();
        }

        public bool ResetHeaderEnPlc(Int64 idMix, int mixNum)
        {
            if (plc319 == null || !plc319.IsConnected)
                return false;

            int offMix;
            int offCode;
            int offItem;
            int offName;
            int offBatch;
            int offCurrent;
            int offLote;

            if (mixNum == 1)
            {
                offMix = 0;
                offCode = 4;
                offItem = 22;
                offName = 34;
                offBatch = 66;
                offCurrent = 68;
                offLote = 70;
                plc319.Write("DB557.DBX0.0", false);
            }
            else if (mixNum == 2)
            {
                offMix = 74;
                offCode = 78;
                offItem = 96;
                offName = 108;
                offBatch = 140;
                offCurrent = 142;
                offLote = 144;
                plc319.Write("DB557.DBX0.1", false);
            }
            else
                return false;

            int db = 864;

            plc319.Write(DataType.DataBlock, db, offMix, 0);
            EscribirStringS7(plc319, db, offCode, 10, "");
            EscribirStringS7(plc319, db, offItem, 10, "");
            EscribirStringS7(plc319, db, offName, 30, "");
            plc319.Write(DataType.DataBlock, db, offCurrent, (short)0);
            plc319.Write(DataType.DataBlock, db, offBatch, (short)0);
            plc319.Write(DataType.DataBlock, db, offLote, 0);
            return true;
        }


        public bool SuspenderY_Reset_SetPoints(Int64 orderId, int mixNum)
        {
            //plc319 = new Plc(plc319_CPUType, plc319_IPAddress, plc319_Rack, plc319_Slot);

            if (!plc319.IsConnected)
                plc319.Open();

            if (plc319 == null || !plc319.IsConnected)
                return false;

            DataOperations dp = new DataOperations();
            SqlConnection cn = new SqlConnection(dp.ConnectionStringAPMS);
            SqlCommand sel = new SqlCommand(
                "SELECT [id], [db] " +
                "FROM dbo.OP_PLC_Set_Point_Mezclados " +
                "WHERE [order_id] = @order_id " +
                "AND [mix_num] = @mix_num " +
                "AND [reiniciado] = 0", cn);
            sel.Parameters.AddWithValue("@order_id", orderId);
            sel.Parameters.AddWithValue("@mix_num", mixNum);

            try
            {
                cn.Open();
                SqlDataReader reader = sel.ExecuteReader();
                int iDb = reader.GetOrdinal("db");

                while (reader.Read())
                {
                    if (reader.IsDBNull(iDb))
                        continue;

                    string direccion = reader.GetString(iDb);
                    int db;
                    int offset;
                    ParseDbD(direccion, out db, out offset);
                    plc319.Write(DataType.DataBlock, db, offset, (float)0f);
                }

                reader.Close();
                sel.Dispose();

                SqlCommand upd = new SqlCommand(
                    "UPDATE dbo.OP_PLC_Set_Point_Mezclados SET [reiniciado] = 1, [fecha_reset] = getdate()  " +
                    "WHERE [order_id] = @order_id AND [mix_num] = @mix_num AND [reiniciado] = 0", cn);
                upd.Parameters.Add("@order_id", System.Data.SqlDbType.Int).Value = orderId;
                upd.Parameters.Add("@mix_num", System.Data.SqlDbType.Int).Value = mixNum;
                upd.ExecuteNonQuery();
                upd.Dispose();

                cn.Close();
                cn.Dispose();
                return true;
            }
            catch
            {
                if (cn.State != System.Data.ConnectionState.Closed)
                    cn.Close();
                cn.Dispose();
                return false;
            }
        }


        private void btn_Finalizar_ItemClick(object sender, DevExpress.XtraBars.ItemClickEventArgs e)
        {
            if (Convert.ToInt32(grdv_Orders.RowCount) <= 0) return;

            string mensaje = "";
            //if (getStatus_OP_mix(idMix) == 90 || getStatus_OP_mix(idMix) == 95) mensaje = "La orden ya se encuentra cerrada." ;
            
            // Si Status=70 solo permite finalizar si active_mix=1 Y
            // allow_suspend=1
            //if (getStatus_OP_mix(idMix) == 70 & getStatus_activeMix_Sts_mix(idMix) != 1 & !PermiteSuspender(idMix)) mensaje = "El mezclado .";
            if (getStatus_OP_mix(idMix) == 70) mensaje = "La orden está activa, primero debe suspender antes de finalizar.";
            if (!PermiteFinalizar(idMix) && getStatus_OP_mix(idMix) != 70) mensaje = "No se puede finalizar el mezclado.";

            //DialogResult r = MessageBox.Show("¿Está seguro de finalizar ésta orden? \nLa orden pasará a estado 80...", "Confirmación", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (mensaje != "")
            {
                MessageBox.Show(mensaje, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                registrarEvento("[Finalizando] " + mensaje);
                btn_Actualizar.PerformClick();
                return;
            }

            DialogResult resultado = MessageBox.Show("¿Esta realmente seguro?", "Confirmación", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (resultado != System.Windows.Forms.DialogResult.Yes) return;

            // Seteando valores en tablas:
            setStatus_OP_mix(idMix, 95);
            //set_active_mix_OP_mix(idMix, 0);
            //set_allow_suspend_OP_mix(idMix, 0);

            //if (mix_fullCode.EndsWith("S")) set_sts_xOrden_Odoo(mix_fullCode.Substring(0, 10), 95); // Marcará como finalizado cuando se finalice el Mix-2 "S" 
            // ---------------------------------

            registrarEvento("[Finalizando] Mezclado finalizado manualmente.");
            btn_Actualizar.PerformClick();
        }

        private void btn_exit_ItemClick(object sender, DevExpress.XtraBars.ItemClickEventArgs e)
        {
            this.Close();
        }
        //----------------------------------------------------------------------------------------------



        private void btn_Produce_ItemClick(object sender, DevExpress.XtraBars.ItemClickEventArgs e)
        {
            btn_Activar_ItemClick(sender, e);
        }

        private void btn_StandBy_ItemClick(object sender, DevExpress.XtraBars.ItemClickEventArgs e)
        {
            btn_Suspender_ItemClick(sender, e);
        }

        private void btn_FinishOrder_ItemClick(object sender, DevExpress.XtraBars.ItemClickEventArgs e)
        {
            btn_Finalizar_ItemClick(sender, e);
        }

        private void btn_Refresh_ItemClick(object sender, DevExpress.XtraBars.ItemClickEventArgs e)
        {
            btn_Actualizar_ItemClick(sender, e);
        }

        private void grdv_Orders_RowClick(object sender, DevExpress.XtraGrid.Views.Grid.RowClickEventArgs e)
        {
            if (e.Button == System.Windows.Forms.MouseButtons.Right)
            {
                ContextMenu_Ordenes.ShowPopup(Cursor.Position);
            }
        }

        private void grdv_Structure_RowClick(object sender, DevExpress.XtraGrid.Views.Grid.RowClickEventArgs e)
        {
            if (e.Button == System.Windows.Forms.MouseButtons.Right)
            {
                ContextMenu_Estructura.ShowPopup(Cursor.Position);
            }
        }

        //-----------------------------------------------------------------------------------------------//
        public static DialogResult InputBox(string title, string promptText, ref string value)
        {
            Form form = new Form();
            Label label = new Label();
            TextBox textBox = new TextBox();
            Button buttonOk = new Button();
            Button buttonCancel = new Button();

            form.Text = title;
            label.Text = promptText;
            textBox.Text = value;

            buttonOk.Text = "OK";
            buttonCancel.Text = "Cancel";
            buttonOk.DialogResult = DialogResult.OK;
            buttonCancel.DialogResult = DialogResult.Cancel;

            label.SetBounds(9, 20, 372, 13);
            textBox.SetBounds(12, 36, 372, 20);
            buttonOk.SetBounds(228, 72, 75, 23);
            buttonCancel.SetBounds(309, 72, 75, 23);

            label.AutoSize = true;
            textBox.Anchor = textBox.Anchor | AnchorStyles.Right;
            buttonOk.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            buttonCancel.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;

            form.ClientSize = new Size(396, 107);
            form.Controls.AddRange(new Control[] { label, textBox, buttonOk, buttonCancel });
            form.ClientSize = new Size(Math.Max(300, label.Right + 10), form.ClientSize.Height);
            form.FormBorderStyle = FormBorderStyle.FixedDialog;
            form.StartPosition = FormStartPosition.CenterScreen;
            form.MinimizeBox = false;
            form.MaximizeBox = false;
            form.AcceptButton = buttonOk;
            form.CancelButton = buttonCancel;

            DialogResult dialogResult = form.ShowDialog();
            value = textBox.Text;
            return dialogResult;
        }

        private void btn_AddComment_ItemClick(object sender, DevExpress.XtraBars.ItemClickEventArgs e)
        {
            //if (InputBox("Nuevo Comentario", "Comentario:", ref comentario) != DialogResult.OK) return;
            Utils.Comment_Add form = new Utils.Comment_Add();
            if (form.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;

            if (form.Comment.Trim() == "") return;

            #region Insertar Notas OP
            try
            {
                #region Parametros_SP_Entrada
                SqlCommand cmd = new SqlCommand();
                cmd.CommandType = CommandType.StoredProcedure;

                cmd.Parameters.Add(new SqlParameter("@order_mix_id", SqlDbType.BigInt));
                cmd.Parameters.Add(new SqlParameter("@note", SqlDbType.VarChar));
                cmd.Parameters.Add(new SqlParameter("@created_by", SqlDbType.Int));
                cmd.Parameters["@order_mix_id"].Value = idMix;
                cmd.Parameters["@note"].Value = form.Comment;
                cmd.Parameters["@created_by"].Value = ActiveUserCode;
                #endregion

                dp.APMS_Exec_SP_Get_Data("OP_Production_Orders_Mix_Insert_Note", cmd);
                cargar_grd_comentarios();
            }
            catch (Exception) { throw; }
            #endregion
        }

        private void grdv_Comments_RowStyle(object sender, DevExpress.XtraGrid.Views.Grid.RowStyleEventArgs e)
        {
            #region AutorRow_Color_Diferente
            if (e.RowHandle == DevExpress.XtraGrid.GridControl.AutoFilterRowHandle)
            {
                e.Appearance.BackColor = Color.FromArgb(200, 255, 255, 204);
            }
            #endregion
        }

        private void grdv_Events_RowStyle(object sender, DevExpress.XtraGrid.Views.Grid.RowStyleEventArgs e)
        {
            #region AutorRow_Color_Diferente
            if (e.RowHandle == DevExpress.XtraGrid.GridControl.AutoFilterRowHandle)
            {
                e.Appearance.BackColor = Color.FromArgb(200, 255, 255, 204);
            }
            #endregion
        }

        private void btn_MarcarManual_ItemClick(object sender, DevExpress.XtraBars.ItemClickEventArgs e)
        {
            if (idBin_Structure > 0)
            {
                MessageBox.Show("El material ya está asignado a un Bin.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (material_is_manual)
            {
                MessageBox.Show("¡El material ya está de forma Manual!", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            try
            {
                #region Parametros_SP_Entrada
                SqlCommand cmd = new SqlCommand();
                cmd.CommandType = CommandType.StoredProcedure;

                cmd.Parameters.Add(new SqlParameter("@material_id", SqlDbType.Int));
                cmd.Parameters.Add(new SqlParameter("@status", SqlDbType.Int));
                cmd.Parameters["@material_id"].Value = idStructure;
                cmd.Parameters["@status"].Value = material_is_manual ? 0 : 1;  // Si tiene 0 pasa a 1, y viceversa.
                #endregion

                dp.APMS_Exec_SP_Get_Data("OP_Structure_Set_Material_is_Manual", cmd);
            }
            catch (Exception) { throw; }
            cargar_grd_ordenes_estructuras();
        }

        private void barButtonItem1_ItemClick(object sender, DevExpress.XtraBars.ItemClickEventArgs e)
        {

            String query = "UPDATE OP_Production_Orders_Main_Mix SET allow_suspend= 1";
            try
            {
                dp.APMS_DoSmallDBOperation(query);
            }
            catch (Exception) { throw; }
        }

        private void btn_MarcarAlarma_ItemClick(object sender, DevExpress.XtraBars.ItemClickEventArgs e)
        {
            if (idBin_Structure > 0)
            {
                MessageBox.Show("El material ya tiene asignado a un Bin..", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (!material_is_manual)
            {
                MessageBox.Show("Solo se pueden activar alarmas a materia Manuales.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            try
            {
                #region Parametros_SP_Entrada
                SqlCommand cmd = new SqlCommand();
                cmd.CommandType = CommandType.StoredProcedure;

                cmd.Parameters.Add(new SqlParameter("@material_id", SqlDbType.Int));
                cmd.Parameters.Add(new SqlParameter("@status", SqlDbType.Int));
                cmd.Parameters["@material_id"].Value = idStructure;
                cmd.Parameters["@status"].Value = require_alarm ? 0 : 1;  // Si tiene 0 pasa a 1, y viceversa.
                #endregion

                dp.APMS_Exec_SP_Get_Data("OP_Structure_Set_Require_Alarm", cmd);
            }
            catch (Exception) { throw; }
            cargar_grd_ordenes_estructuras();
        }

        private void OP_Production_Orders_Planner_Load(object sender, EventArgs e)
        {
            //if (Classes.Globals.CTS_ServerName == "Servidor de Desarrollo") barHeaderItem1.Appearance.BackColor = Color.Aqua;
            
        }

        private void barStaticItem1_ItemDoubleClick(object sender, DevExpress.XtraBars.ItemClickEventArgs e)
        {
        }

        private void btn_Details_ItemClick(object sender, DevExpress.XtraBars.ItemClickEventArgs e)
        {
            OP_Production_Orders_Details form = new OP_Production_Orders_Details(idOrdenACS);
            form.ShowDialog();
        }

        private void btnc_Details_ItemClick(object sender, DevExpress.XtraBars.ItemClickEventArgs e)
        {
            btn_Details_ItemClick(sender,e);
        }

        private void btn_IntakeReport_ItemClick(object sender, DevExpress.XtraBars.ItemClickEventArgs e)
        {
            Reports.IntakeReport form = new Reports.IntakeReport();
            form.Show();
        }

        private void btn_IntakeLiveReport_ItemClick(object sender, DevExpress.XtraBars.ItemClickEventArgs e)
        {
            Reports.IntakeViewer form = new Reports.IntakeViewer();
            form.Show();
        }

        private void btn_esPostpellet_ItemClick(object sender, DevExpress.XtraBars.ItemClickEventArgs e)
        {
        }

        private void btn_espospelet_ItemClick(object sender, DevExpress.XtraBars.ItemClickEventArgs e)
        {
            //if( !(itemType=="RM" & (idMaterial==31 || idMaterial==36))) // 36 Aceite de Tilapia, 31 Aceite de Pescado
            if (!(itemType == "RM" & codigoMP.Substring(0,4)=="1004")) // 36 Aceite de Tilapia, 31 Aceite de Pescado
            {
                MessageBox.Show("Solo se permite marcar como Pospelet los liquidos.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            try
            {
                #region Parametros_SP_Entrada
                SqlCommand cmd = new SqlCommand();
                cmd.CommandType = CommandType.StoredProcedure;

                cmd.Parameters.Add(new SqlParameter("@material_id", SqlDbType.Int));
                cmd.Parameters.Add(new SqlParameter("@status", SqlDbType.Int));
                cmd.Parameters["@material_id"].Value = idStructure;
                cmd.Parameters["@status"].Value = is_postpellet ? 0 : 1;  // Si tiene 0 pasa a 1, y viceversa.
                #endregion

                dp.APMS_Exec_SP_Get_Data("OP_Structure_Set_is_postpellet", cmd);
            }
            catch (Exception) { throw; }
            cargar_grd_ordenes_estructuras();
        }

        private void btn_DetalleBatch_ItemClick(object sender, DevExpress.XtraBars.ItemClickEventArgs e)
        {
            //Reports.IntakeBatchViewer form = new Reports.IntakeBatchViewer();
            IntakeBatchViewerFull form = new IntakeBatchViewerFull();
            form.Show();
        }

        private void grdv_Structure_CellValueChanged(object sender, DevExpress.XtraGrid.Views.Base.CellValueChangedEventArgs e)
        {
            //
            if (e.Column.FieldName == "")
            {

            }
        }

        private void repositoryItemButtonEdit1_ButtonClick(object sender, DevExpress.XtraEditors.Controls.ButtonPressedEventArgs e)
        {
            GestionPostPellet();
            //gridView.SetFocusedRowCellValue("kg_batch", postP);
        }

        void GestionPostPellet()
        {
            var gridView = (GridView)grd_Structure.FocusedView;
            var row = gridView.GetFocusedDataRow();

            if (Convert.ToInt64(row["estado"]) < 70)
            {
                if (Convert.ToInt64(row["material_group"]) == 3)//3 indica material group de Liquidos
                {
                    decimal valor_Form = Convert.ToDecimal(row["kg_batch"]);
                    string val = "";
                    InputBox("Cant. para Postpellet", "Indique la cantidad que se va aplicar en postpellet", ref val);

                    decimal postP = 0;
                    try
                    {
                        postP = Convert.ToDecimal(val);
                    }
                    catch
                    {
                        MessageBox.Show("Debe ingresar un numero valido!", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }

                    if (postP <= valor_Form)
                    {
                        //Update en la estructura
                        try
                        {
                            SqlConnection conn = new SqlConnection(dp.ConnectionStringAPMS);
                            conn.Open();
                            idStructure = int.Parse(row["record_id"].ToString());
                            string sql = "";
                            if (postP > 0)
                            {
                                sql = @"UPDATE [dbo].[OP_Production_Orders_Structure]
                                         SET [is_postpellet] = 1
                                            ,[cant_postpellet] = cast('" + postP + "' as decimal(10,2))," +
                                                "[cant_mezcla] = cast('" + (valor_Form - postP).ToString() + "' as decimal(10,2)) " +
                                              " WHERE id = " + idStructure;
                            }
                            else
                            {
                                sql = @"UPDATE [dbo].[OP_Production_Orders_Structure]
                                         SET [is_postpellet] = 0
                                            ,[cant_postpellet] = cast('" + postP + "' as decimal(10,2))," +
                                                "[cant_mezcla] = cast('" + (valor_Form - postP).ToString() + "' as decimal(10,2)) " +
                                              " WHERE id = " + idStructure;
                            }
                            SqlCommand cmd = new SqlCommand(sql, conn);
                            cmd.ExecuteNonQuery();
                            cargar_grd_ordenes_estructuras();
                        }
                        catch (Exception ec)
                        {
                            MessageBox.Show(ec.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    }
                    else
                    {
                        MessageBox.Show("No puede ingresar un valor mayor al de la formula!", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
                else
                {
                    MessageBox.Show("Solo se puede dividir la cantidad a dosificar en postpellet para Materiales de tipo liquidos!", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            else
            {
                MessageBox.Show("Solo se permite modificar la cantidad en postpellet cuando la orden esta desmontada!", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
        }

        private void barButtonItem4_ItemClick(object sender, DevExpress.XtraBars.ItemClickEventArgs e)
        {
            frmOrdersMicro frm = new frmOrdersMicro();
            frm.Show();
        }

        private void barButtonItem5_ItemClick(object sender, DevExpress.XtraBars.ItemClickEventArgs e)
        {
            //Revertir poner en manual el material
            if (material_is_manual)
            {
                try
                {
                    #region Parametros_SP_Entrada
                    SqlCommand cmd = new SqlCommand();
                    cmd.CommandType = CommandType.StoredProcedure;

                    cmd.Parameters.Add(new SqlParameter("@material_id", SqlDbType.Int));
                    //cmd.Parameters.Add(new SqlParameter("@status", SqlDbType.Int));
                    cmd.Parameters["@material_id"].Value = idStructure;
                    //cmd.Parameters["@status"].Value = material_is_manual ? 0 : 1;  // Si tiene 0 pasa a 1, y viceversa.
                    #endregion

                    dp.APMS_Exec_SP_Get_Data("OP_Structure_Set_Material_is_Manual_revert", cmd);
                }
                catch (Exception ec)
                {
                    MessageBox.Show(ec.Message);
                }
                cargar_grd_ordenes_estructuras();
            }
            else
            {
                MessageBox.Show("El material no esta seteado en MANUAL, No se ejecuto ninguna accion!", "ERROR", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
        }

        //-----------------------------------------------------------------------------------------------//

        #endregion

        private void repositoryItemButtonEdit1_Click(object sender, EventArgs e)
        {
            GestionPostPellet();
        }

        private void timerValidacionStock_Tick(object sender, EventArgs e)
        {
            ////sp_get_activate_suspension_out_stock
            //if (ValidacionInventariosPRD())
            //{
            //    cargar_grd_ordenes();
            //}

            //Comentado el 17 feb 2026
            //cargar_grd_ordenes();

            for (int i = 0; i < grdv_Orders.RowCount; i++)
            {
                var row = grdv_Orders.GetRow(i);

                if (row != null)
                {
                    int estado_row = Convert.ToInt32(grdv_Orders.GetRowCellValue(i, "mix_status"));
                    if (estado_row == 70)
                    {
                        idMix = Convert.ToInt32(grdv_Orders.GetRowCellValue(i, "mix_id"));
                        PermitirMontar(idMix);
                    }
                }
            }
        }

        private bool ValidacionInventariosPRD()
        {
            bool r = false;
            try
            {
                DataOperations dp = new DataOperations();
                SqlConnection con = new SqlConnection(dp.ConnectionStringAPMS);
                con.Open();

                SqlCommand cmd = new SqlCommand("sp_get_activate_suspension_out_stock", con);
                cmd.CommandType = CommandType.StoredProcedure;
                //cmd.Parameters.AddWithValue("@idbodega", idBodega);
                r = Convert.ToBoolean(cmd.ExecuteScalar());
                con.Close();
            }
            catch (Exception ec)
            {
                MessageBox.Show(ec.Message);
            }
            return r;
        }

        private void grdv_Orders_CellValueChanging(object sender, DevExpress.XtraGrid.Views.Base.CellValueChangedEventArgs e)
        {
            
        }

        private void grdv_Orders_CellValueChanged(object sender, DevExpress.XtraGrid.Views.Base.CellValueChangedEventArgs e)
        {
            var gridView = (GridView)grd_Orders.FocusedView;
            dsARM.OrdenesRecetasRow row = (dsARM.OrdenesRecetasRow)grdv_Orders.GetDataRow(e.RowHandle);
            //dsARM.OrdenesRecetasRow row = (dsARM.OrdenesRecetasRow)gridView.GetFocusedDataRow();
            

            int batch_old = row.cant_batch_run;
            switch (e.Column.FieldName)
            {
                case "alarma_micros":
                    if (row.mix_status == 70 && row.mix_num == 1)
                    {
                        bool BitAlarma = Convert.ToBoolean(e.Value);
                        //SetUpdateAlarmaMicroIngredientes3ernivel
                        //@bit_alarma_micros bit,
                        //@mix_id bigint
                        //DB798.DBX6.0
                        //Bit_Sin_Bascula

                        plc319 = new Plc(plc319_CPUType, plc319_IPAddress, plc319_Rack, plc319_Slot);

                        if (!plc319.IsConnected)
                            plc319.Open();

                        if (plc319.IsConnected)
                        {
                            //Si lleva micros valor en 0. Sino lleve micros en 1
                            if (BitAlarma)
                                plc319.Write("DB798.DBX6.1", 0);
                            else
                                plc319.Write("DB798.DBX6.1", 1);
                        }

                        //plc319.Write("db459.dbd12", 0);
                        //bool binPruebas = false;
                        //try
                        //{
                        //    binPruebas = Convert.ToBoolean(plc319.Read("DB798.DBX6.1"));
                        //    MessageBox.Show(binPruebas.ToString());
                        //}
                        //catch { }



                        try
                        {
                            DataOperations dp = new DataOperations();
                            SqlConnection con = new SqlConnection(dp.ConnectionStringAPMS);
                            con.Open();

                            SqlCommand cmd = new SqlCommand("dbo.SetUpdateAlarmaMicroIngredientes3ernivel", con);
                            cmd.CommandType = CommandType.StoredProcedure;
                            cmd.Parameters.AddWithValue("@bit_alarma_micros", BitAlarma);
                            cmd.Parameters.AddWithValue("@mix_id", row.mix_id);
                            cmd.ExecuteScalar();
                            con.Close();
                        }
                        catch (Exception ec)
                        {
                            CajaDialogo.Error(ec.Message);
                        }
                    }
                    else
                    {
                        row.alarma_micros = Convert.ToBoolean(e.OldValue);
                    }
                    break;
                case "cant_batch_run":
                    //int batch_new = Convert.ToInt32(e.Value); 
                    int batch_new = row.cant_batch_run;

                    //Leer el idle del mezclado
                    plc319 = new Plc(plc319_CPUType, plc319_IPAddress, plc319_Rack, plc319_Slot);

                    if (!plc319.IsConnected)
                        plc319.Open();

                    bool idle_1;
                    idle_1 = Convert.ToBoolean(plc319.Read("db414.dbx1.0"));

                    //Si el idle_1 es verdadero siginifica que el mezclado esta en play
                    //Si el mezclado esta activo no permitiremos cambiar la cantidad de batch
                    if (idle_1 == true)// && row.cant_batch_run > 0)
                    {
                        CajaDialogo.Error("El mezclado esta activo, no se permite cambiar la cantidad de batch previamente establecida");
                        return;
                    }

                    int id_mp = 0;

                    string MpName;
                    decimal vcant_inv=0, vcant_req=0, kg_by_batch = 0;
                    int CantBatchAllow = 0;

                    if(row.mix_status != 70)
                    {
                        return;
                    }

                    int mix_id = row.mix_id;

                    if (batch_new == 0)
                    {
                       

                        //Update RUN BATCH
                        try
                        {
                            plc319 = new Plc(plc319_CPUType, plc319_IPAddress, plc319_Rack, plc319_Slot);

                            if (!plc319.IsConnected)
                                plc319.Open();

                            //Borrar el valor de la variable
                            plc319.Write("db459.dbd12", 0);

                            DataOperations dp = new DataOperations();
                            SqlConnection con = new SqlConnection(dp.ConnectionStringAPMS);
                            con.Open();
                            SqlCommand cmd = new SqlCommand("[dbo].[sp_set_update_batch_run_mix_id]", con);
                            cmd.CommandType = CommandType.StoredProcedure;
                            cmd.Parameters.AddWithValue("@mix_id", mix_id);// row.mix_id);
                            cmd.Parameters.AddWithValue("@cant_batch", 0);
                            cmd.ExecuteNonQuery();
                            con.Close();
                        }
                        catch (Exception ec)
                        {
                            MessageBox.Show(ec.Message);
                        }

                        grdv_Orders.CellValueChanged -= new DevExpress.XtraGrid.Views.Base.CellValueChangedEventHandler(grdv_Orders_CellValueChanged);
                        row.cant_batch_run = 0;
                        dsARM1.AcceptChanges();
                        grdv_Orders.CellValueChanged += new DevExpress.XtraGrid.Views.Base.CellValueChangedEventHandler(grdv_Orders_CellValueChanged);


                        return;
                    }

                    //Validar stock MP
                    try
                    {
                        DataOperations dp = new DataOperations();
                        SqlConnection con = new SqlConnection(dp.ConnectionStringAPMS);
                        con.Open();

                        SqlCommand cmd = new SqlCommand("[dbo].[sp_get_activate_suspension_order_out_stock_scada_v4]", con);
                        cmd.CommandType = CommandType.StoredProcedure;
                        cmd.Parameters.AddWithValue("@id_main_mix", mix_id);// row.mix_id);
                        cmd.Parameters.AddWithValue("@cant_batch", batch_new);
                        //id_mp = Convert.ToInt32(cmd.ExecuteScalar());
                        SqlDataReader dr = cmd.ExecuteReader();
                        if (dr.Read())
                        {
                            id_mp = dr.GetInt32(0);
                            //if (!dr.IsDBNull(dr.GetOrdinal("mp_name")))
                            //    MpName = dr.GetString(1);
                            //else
                            //    MpName = "N/D";

                            if (!dr.IsDBNull(dr.GetOrdinal("inventario")))
                                vcant_inv = dr.GetDecimal(2);

                            if (!dr.IsDBNull(dr.GetOrdinal("requerido")))
                                vcant_req = dr.GetDecimal(3);

                            if (!dr.IsDBNull(dr.GetOrdinal("cant_por_batch")))
                                kg_by_batch = dr.GetDecimal(4);

                            if (!dr.IsDBNull(dr.GetOrdinal("batch_disponibles")))
                                CantBatchAllow = dr.GetInt32(5);

                        }
                        dr.Close();
                        con.Close();
                    }
                    catch (Exception ec)
                    {
                        MessageBox.Show(ec.Message);
                    }

                    if (id_mp > 0)
                    {
                        //Hay materia prima corta de inventario para la cantidad de batch prevista.
                        MateriaPrima mp = new MateriaPrima();
                        if (mp.RecuperarRegistro(id_mp))
                        {
                            //CajaDialogo.Error("La cantidad de batch excede el inventario de la Materia Prima: " + mp.Nombre 
                            //                  +" en BG018, por favor revise el inventario en bodega de Produccion (BG018)");
                            //grd_Orders.cell
                            //grdv_Orders.CellValueChanged -= new DevExpress.XtraGrid.Views.Base.CellValueChangedEventHandler(grdv_Orders_CellValueChanged);
                            //row.cant_batch_run = 0;
                            //dsARM1.AcceptChanges();
                            //grdv_Orders.CellValueChanged += new DevExpress.XtraGrid.Views.Base.CellValueChangedEventHandler(grdv_Orders_CellValueChanged);

                            string mp_parametro = mp.ItemCode + " - " + mp.Nombre;
                            frmMsjErrorBatchSinINV frm = new frmMsjErrorBatchSinINV(mp_parametro, vcant_inv, vcant_req, kg_by_batch, CantBatchAllow);
                            if(frm.ShowDialog() == DialogResult.OK)
                            {
                                if (frm.Aplicar)
                                {
                                    //grdv_Orders.CellValueChanged -= new DevExpress.XtraGrid.Views.Base.CellValueChangedEventHandler(grdv_Orders_CellValueChanged);
                                    //row.cant_batch_run = CantBatchAllow;
                                    //dsARM1.AcceptChanges();
                                    //grdv_Orders.CellValueChanged += new DevExpress.XtraGrid.Views.Base.CellValueChangedEventHandler(grdv_Orders_CellValueChanged);

                                    //Update RUN BATCH
                                    try
                                    {
                                        

                                        DataOperations dp = new DataOperations();
                                        SqlConnection con = new SqlConnection(dp.ConnectionStringAPMS);
                                        con.Open();
                                        SqlCommand cmd = new SqlCommand("[dbo].[sp_set_update_batch_run_mix_id]", con);
                                        cmd.CommandType = CommandType.StoredProcedure;
                                        cmd.Parameters.AddWithValue("@mix_id", mix_id);// row.mix_id);
                                        cmd.Parameters.AddWithValue("@cant_batch", CantBatchAllow);
                                        cmd.ExecuteNonQuery();
                                        con.Close();

                                        //plc319 = new Plc(plc319_CPUType, plc319_IPAddress, plc319_Rack, plc319_Slot);

                                        //if (!plc319.IsConnected)
                                        //    plc319.Open();

                                        ////Borrar el valor de la variable
                                        //plc319.Write("db459.dbd12", batch_new);
                                    }
                                    catch (Exception ec)
                                    {
                                        MessageBox.Show(ec.Message);
                                    }

                                    row.cant_batch_run = CantBatchAllow;

                                    dsARM1.AcceptChanges();
                                    //e.OldValue = CantBatchAllow;
                                    grdv_Orders_CellValueChanged(sender, e);
                                }
                                else
                                {
                                    grdv_Orders.CellValueChanged -= new DevExpress.XtraGrid.Views.Base.CellValueChangedEventHandler(grdv_Orders_CellValueChanged);
                                    row.cant_batch_run = 0;
                                    dsARM1.AcceptChanges();
                                    grdv_Orders.CellValueChanged += new DevExpress.XtraGrid.Views.Base.CellValueChangedEventHandler(grdv_Orders_CellValueChanged);

                                    //Update RUN BATCH
                                    try
                                    {
                                        

                                        DataOperations dp = new DataOperations();
                                        SqlConnection con = new SqlConnection(dp.ConnectionStringAPMS);
                                        con.Open();
                                        SqlCommand cmd = new SqlCommand("[dbo].[sp_set_update_batch_run_mix_id]", con);
                                        cmd.CommandType = CommandType.StoredProcedure;
                                        cmd.Parameters.AddWithValue("@mix_id", mix_id);// row.mix_id);
                                        cmd.Parameters.AddWithValue("@cant_batch", 0);
                                        cmd.ExecuteNonQuery();
                                        con.Close();

                                        plc319 = new Plc(plc319_CPUType, plc319_IPAddress, plc319_Rack, plc319_Slot);

                                        if (!plc319.IsConnected)
                                            plc319.Open();

                                        //Borrar el valor de la variable
                                        plc319.Write("db459.dbd12", 0);
                                    }
                                    catch (Exception ec)
                                    {
                                        MessageBox.Show(ec.Message);
                                    }
                                }
                            }
                        }
                    }
                    else
                    {
                        //Update RUN BATCH
                        try
                        {
                            plc319 = new Plc(plc319_CPUType, plc319_IPAddress, plc319_Rack, plc319_Slot);

                            if (!plc319.IsConnected)
                                plc319.Open();

                            //Escribir el valor de la variable
                            plc319.Write("db459.dbd12", batch_new);
                            
                            DataOperations dp = new DataOperations();
                            SqlConnection con = new SqlConnection(dp.ConnectionStringAPMS);
                            con.Open();
                            SqlCommand cmd = new SqlCommand("[dbo].[sp_set_update_batch_run_mix_id]", con);
                            cmd.CommandType = CommandType.StoredProcedure;
                            cmd.Parameters.AddWithValue("@mix_id", mix_id);// row.mix_id);
                            cmd.Parameters.AddWithValue("@cant_batch", batch_new);
                            cmd.ExecuteNonQuery();
                            con.Close();
                        }
                        catch (Exception ec)
                        {
                            MessageBox.Show(ec.Message);
                        }
                    }


                    


                    break;
            }
        }

        private void tResetOrdenFinalizada_Tick(object sender, EventArgs e)
        {
            //Vamos a ver si hay alguna orden que finalizó sus batchs.
            //Para aplicar un reset en los set points.
            try
            {
                DataOperations dp = new DataOperations();
                SqlConnection con = new SqlConnection(dp.ConnectionStringAPMS);
                con.Open();
                SqlCommand cmd = new SqlCommand("[dbo].[sp_get_cant_ordenes_finalizadas_consola]", con);
                cmd.CommandType = CommandType.StoredProcedure;
                //cmd.Parameters.AddWithValue("@cant_batch", batch_new);
                int cant_ordenes = Convert.ToInt32(cmd.ExecuteScalar());
                

                if( cant_ordenes > 0 ) 
                {
                    //Vamos a sacar la orden pendiente de resetear
                    cmd = new SqlCommand("[dbo].[sp_get_last_orden_finalizada_consola]", con);
                    cmd.CommandType = CommandType.StoredProcedure;
                    Int64 _MainMix_id = Convert.ToInt64(cmd.ExecuteScalar());

                    OP_Production_Orders_Main_Mix MainMix = new OP_Production_Orders_Main_Mix();
                    //Escribir el reset a los bines para el guardado PLC.
                    if (MainMix.RecuperarRegistro(_MainMix_id))
                    {
                        if (ResetHeaderEnPlc(_MainMix_id, MainMix.mix_num))
                        {
                            //Reseteamos los set points de los bines del mezclado
                            SuspenderY_Reset_SetPoints(MainMix.order_id, MainMix.mix_num);
                            
                            //Etiquetas de receta cargada, las apagamos 
                            if (MainMix.mix_num == 1)
                            {
                                plc319.Write("DB438.DBX169.0", false);
                            }

                            if (MainMix.mix_num == 2)
                            {
                                plc319.Write("DB438.DBX169.1", false);
                            }

                            //Cerramos el registro en MSSQL
                            cmd = new SqlCommand("[dbo].[sp_set_cerrada_orden_finalizada_consola]", con);
                            cmd.CommandType = CommandType.StoredProcedure;
                            cmd.Parameters.AddWithValue("@id_main_mix", _MainMix_id);
                            cmd.ExecuteNonQuery();
                        }
                    }
                }
                con.Close();
                dxErrorProviderAPMS.ClearErrors();
            }
            catch (Exception ec)
            {
                //MessageBox.Show(ec.Message);
                dxErrorProviderAPMS.SetError(cmdErroresAPMS, ec.Message);

            }
        }

        private void cmdErroresAPMS_Click(object sender, EventArgs e)
        {
            dxErrorProviderAPMS.ClearErrors();
        }
    }
}